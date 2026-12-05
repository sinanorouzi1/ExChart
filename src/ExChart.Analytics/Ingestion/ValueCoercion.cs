using System.Globalization;

namespace ExChart.Analytics.Ingestion;

public sealed record NumberTraits(bool HasCurrencySymbol, bool HasPercentSign, bool HasGroupSeparators)
{
    public static readonly NumberTraits None = new(false, false, false);
}

/// <summary>
/// Strict, culture-explicit value coercion. Ambiguous formats (for example 01/02/2024 or 1.234,56)
/// are intentionally not guessed: guessing produces wrong analytics, which is worse than a text column.
/// </summary>
public static class ValueCoercion
{
    private static readonly string[] CurrencySymbols = ["$", "€", "£", "¥", "₹", "₽", "₩", "R$", "CHF", "kr"];

    public static bool IsBlank(object? value) => value switch
    {
        null => true,
        string s => string.IsNullOrWhiteSpace(s),
        _ => false,
    };

    public static string AsText(object? value) => value switch
    {
        null => string.Empty,
        string s => s.Trim(),
        DateTime dt => dt.TimeOfDay == TimeSpan.Zero
            ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset dto => AsText(dto.UtcDateTime),
        bool b => b ? "true" : "false",
        double d => FormatNumber((decimal)d),
        decimal m => FormatNumber(m),
        float f => FormatNumber((decimal)f),
        int i => i.ToString(CultureInfo.InvariantCulture),
        long l => l.ToString(CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty,
    };

    public static string FormatNumber(decimal value) =>
        // Drop trailing zeros so 12.50 and 12.5 group together deterministically.
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    public static bool TryDecimal(object? value, out decimal result, out NumberTraits traits)
    {
        traits = NumberTraits.None;
        switch (value)
        {
            case decimal m:
                result = m;
                return true;
            case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                result = (decimal)d;
                return true;
            case float f when !float.IsNaN(f) && !float.IsInfinity(f):
                result = (decimal)f;
                return true;
            case int i:
                result = i;
                return true;
            case long l:
                result = l;
                return true;
            case string s:
                return TryParseNumber(s, out result, out traits);
            default:
                result = 0;
                return false;
        }
    }

    public static bool TryParseNumber(string raw, out decimal value, out NumberTraits traits)
    {
        value = 0;
        var currency = false;
        var percent = false;
        var grouped = false;

        var text = raw.Trim();
        if (text.Length == 0)
        {
            traits = NumberTraits.None;
            return false;
        }

        var negative = false;
        if (text.Length > 2 && text[0] == '(' && text[^1] == ')')
        {
            negative = true;
            text = text[1..^1].Trim();
        }

        foreach (var symbol in CurrencySymbols)
        {
            if (text.StartsWith(symbol, StringComparison.Ordinal))
            {
                currency = true;
                text = text[symbol.Length..].Trim();
            }
            else if (text.EndsWith(symbol, StringComparison.Ordinal))
            {
                currency = true;
                text = text[..^symbol.Length].Trim();
            }
        }

        if (text.EndsWith('%'))
        {
            percent = true;
            text = text[..^1].Trim();
        }

        if (text.Contains(','))
        {
            // Only accept commas when they are true thousands separators: 1,234 / 1,234.56 /
            // 12,345,678. Anything else (1,23 or 1,2345) is ambiguous and stays text.
            var groups = text.Split(',');
            var validGrouping = groups.Length > 1
                && groups[0].TrimStart('-', '+').Length is >= 1 and <= 3
                && groups.Skip(1).SkipLast(1).All(g => g.Length == 3 && g.All(char.IsAsciiDigit))
                && IsThousandsTail(groups[^1]);
            if (!validGrouping)
            {
                traits = NumberTraits.None;
                return false;
            }

            grouped = true;
            text = string.Concat(groups);
        }

        if (!decimal.TryParse(
                text,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            traits = NumberTraits.None;
            return false;
        }

        if (negative)
        {
            parsed = -parsed;
        }

        value = percent ? parsed / 100m : parsed;
        traits = new NumberTraits(currency, percent, grouped);
        return true;
    }

    private static bool IsThousandsTail(string group)
    {
        var separator = group.IndexOf('.', StringComparison.Ordinal);
        var whole = separator < 0 ? group : group[..separator];
        var fraction = separator < 0 ? string.Empty : group[(separator + 1)..];
        return whole.Length == 3
            && whole.All(char.IsAsciiDigit)
            && (separator < 0 || (fraction.Length > 0 && fraction.All(char.IsAsciiDigit)));
    }

    public static bool TryDate(object? value, out DateTimeOffset result)
    {
        switch (value)
        {
            case DateTime dt:
                result = new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc));
                return true;
            case DateTimeOffset dto:
                result = dto.ToUniversalTime();
                return true;
            case string s:
                return TryParseDate(s, out result);
            default:
                result = default;
                return false;
        }
    }

    public static bool TryParseDate(string raw, out DateTimeOffset result)
    {
        result = default;
        var text = raw.Trim();
        if (text.Length < 6)
        {
            return false;
        }

        // All-digit strings are identifiers or numbers, not dates.
        if (text.All(char.IsAsciiDigit))
        {
            return false;
        }

        var hasDateShape = text.Contains('-') || text.Contains('/') || text.Contains('.') || text.Contains(':');
        if (!hasDateShape)
        {
            return false;
        }

        return DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
            out result);
    }

    public static bool TryBoolean(object? value, out bool result)
    {
        switch (value)
        {
            case bool b:
                result = b;
                return true;
            case string s:
                switch (s.Trim().ToLowerInvariant())
                {
                    case "true":
                    case "yes":
                        result = true;
                        return true;
                    case "false":
                    case "no":
                        result = false;
                        return true;
                }

                break;
        }

        result = false;
        return false;
    }

    /// <summary>True when a numeric column name suggests it stores an identifier rather than a measure.</summary>
    public static bool LooksLikeIdentifierName(string name)
    {
        var normalized = name.Trim().ToLowerInvariant();
        return normalized is "id" or "key" or "sku" or "guid"
            || normalized.EndsWith(" id", StringComparison.Ordinal)
            || normalized.EndsWith("_id", StringComparison.Ordinal)
            || normalized.EndsWith("id", StringComparison.Ordinal) && normalized.Length > 2
            || normalized.EndsWith("no", StringComparison.Ordinal)
            || normalized.EndsWith("no.", StringComparison.Ordinal)
            || normalized.EndsWith("number", StringComparison.Ordinal)
            || normalized.EndsWith("code", StringComparison.Ordinal)
            || normalized.Contains("invoice", StringComparison.Ordinal)
            || normalized.Contains("order #", StringComparison.Ordinal);
    }
}
