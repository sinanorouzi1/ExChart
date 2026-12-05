namespace ExChart.Analytics.Profiling;

/// <summary>Column-name vocabulary used by the semantic layer. Kept in one place so detection rules
/// are reviewable and testable rather than scattered string checks.</summary>
internal static class SemanticHints
{
    private static readonly string[] CurrencyTerms =
    [
        "revenue", "sales", "amount", "price", "cost", "profit", "expense", "spend", "fee", "salary",
        "budget", "income", "turnover", "tax", "payment", "charge", "invoice total", "gross", "net sales",
    ];

    private static readonly string[] PercentageTerms =
    [
        "percent", "pct", "margin", "rate", "ratio", "share", "discount", "growth", "conversion", "churn",
        "%",
    ];

    private static readonly string[] QuantityTerms =
    [
        "qty", "quantity", "units", "unit count", "volume", "stock", "pieces", "boxes", "seats", "headcount",
    ];

    private static readonly string[] AverageTerms =
    [
        "age", "score", "rating", "duration", "days", "hours", "years", "satisfaction", "nps", "weight",
        "height", "salary grade", "tenure",
    ];

    private static readonly string[] GeographicTerms =
    [
        "country", "region", "state", "province", "city", "town", "territory", "zone", "location", "market",
        "district", "postal", "zip", "county", "continent",
    ];

    private static readonly string[] CustomerCountTerms = ["customer", "client", "account", "member", "user"];

    public static bool MentionsCurrency(string name) => ContainsAny(name, CurrencyTerms);

    public static bool MentionsPercentage(string name) => ContainsAny(name, PercentageTerms);

    public static bool MentionsQuantity(string name) => ContainsAny(name, QuantityTerms);

    public static bool SuggestsAverage(string name) => ContainsAny(name, AverageTerms);

    public static bool MentionsGeography(string name) => ContainsAny(name, GeographicTerms);

    public static bool MentionsCustomer(string name) => ContainsAny(name, CustomerCountTerms);

    /// <summary>Entity keys (customer, product) repeat across rows by design; record keys (order, invoice)
    /// should not.</summary>
    public static bool IsEntityKey(string name) =>
        ContainsAny(name, [.. CustomerCountTerms, "product", "employee", "store", "supplier", "vendor"]);

    public static bool IsRevenueLike(string name) =>
        ContainsAny(name, ["revenue", "sales", "turnover", "income", "gross", "net sales"]);

    public static bool IsCostLike(string name) =>
        ContainsAny(name, ["cost", "expense", "cogs", "spend", "fee", "tax", "charge"]);

    public static bool IsYearLike(string name) => ContainsAny(name, ["year", "fiscal year", "fy"]);

    private static bool ContainsAny(string name, IEnumerable<string> terms)
    {
        var normalized = name.Trim().ToLowerInvariant();
        foreach (var term in terms)
        {
            if (normalized.Contains(term, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
