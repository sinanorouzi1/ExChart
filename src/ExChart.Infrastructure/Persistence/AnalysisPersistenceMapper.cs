using ExChart.Analytics;
using ExChart.Analytics.Analytics;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Persistence;

namespace ExChart.Infrastructure.Persistence;

/// <summary>
/// Maps the analytical contracts onto persistence rows. The analytics pipeline is not modified:
/// this mapper is the only place that knows both models.
/// </summary>
internal static class AnalysisPersistenceMapper
{
    public static DatasetVersion MapVersion(
        AnalysisResult analysis,
        Guid organizationId,
        Guid datasetId,
        int versionNumber,
        DateTimeOffset now)
    {
        var version = new DatasetVersion
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            DatasetId = datasetId,
            VersionNumber = versionNumber,
            SheetName = analysis.SelectedSheet,
            RowCount = checked((int)analysis.Profile.RowCount),
            ColumnCount = analysis.Profile.ColumnCount,
            DuplicateRowCount = analysis.Profile.DuplicateRowCount,
            QualityScore = analysis.Profile.Quality.Score,
            QualityMethodology = analysis.Profile.Quality.Methodology.ToList(),
            CreatedAt = now,
        };

        foreach (var column in analysis.Profile.Columns)
        {
            var mapped = new DatasetColumn
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DatasetVersionId = version.Id,
                Ordinal = column.Index,
                Name = column.Name,
                DataType = column.DataType.ToString(),
                SemanticType = column.SemanticType.ToString(),
                NonNullCount = column.NonNullCount,
                NullCount = column.NullCount,
                DistinctCount = column.DistinctCount,
                MinValue = column.Numeric?.Min,
                MaxValue = column.Numeric?.Max,
                SumValue = column.Numeric?.Sum,
                Mean = column.Numeric?.Mean,
                Median = column.Numeric?.Median,
                StandardDeviation = column.Numeric?.StandardDeviation,
                P25 = column.Numeric?.P25,
                P75 = column.Numeric?.P75,
                OutlierCount = column.Numeric?.OutlierCount,
                EarliestDate = column.Temporal?.Earliest,
                LatestDate = column.Temporal?.Latest,
                DistinctDays = column.Temporal?.DistinctDays,
                SpanDays = column.Temporal?.SpanDays,
                TypeConfidence = column.TypeConfidence,
                SampleValues = column.SampleValues.ToList(),
            };

            var ordinal = 0;
            foreach (var topValue in column.TopValues)
            {
                mapped.TopValues.Add(new ColumnTopValue
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organizationId,
                    DatasetColumnId = mapped.Id,
                    Ordinal = ordinal++,
                    Value = topValue.Value,
                    Count = topValue.Count,
                    Share = topValue.Share,
                });
            }

            version.Columns.Add(mapped);
        }

        foreach (var issue in analysis.Profile.Issues)
        {
            version.QualityIssues.Add(new QualityIssue
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DatasetVersionId = version.Id,
                Code = issue.Code,
                Severity = issue.Severity.ToString(),
                Message = issue.Message,
                ColumnName = issue.ColumnName,
            });
        }

        foreach (var metric in analysis.SemanticModel.Metrics)
        {
            version.Metrics.Add(new Metric
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DatasetVersionId = version.Id,
                MetricKey = metric.Id,
                Name = metric.Name,
                Description = metric.Description,
                Aggregation = metric.Aggregation.ToString(),
                SourceColumn = metric.SourceColumn,
                Unit = metric.Unit,
                Format = metric.Format,
                Confidence = metric.Confidence,
                Rationale = metric.Rationale,
                ExpressionOperator = metric.Expression?.Operator.ToString(),
                ExpressionLeftMetricKey = metric.Expression?.LeftMetricId,
                ExpressionRightMetricKey = metric.Expression?.RightMetricId,
                ExpressionConstant = metric.Expression?.Constant,
            });
        }

        foreach (var dimension in analysis.SemanticModel.Dimensions)
        {
            version.Dimensions.Add(new Dimension
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DatasetVersionId = version.Id,
                DimensionKey = dimension.Id,
                Name = dimension.Name,
                Column = dimension.Column,
                Kind = dimension.Kind.ToString(),
                Cardinality = dimension.Cardinality,
                Confidence = dimension.Confidence,
                Rationale = dimension.Rationale,
            });
        }

        return version;
    }

    public static Dashboard MapDashboard(
        DashboardPlan plan,
        IReadOnlyList<WidgetSeries> widgetSeries,
        Guid organizationId,
        Guid datasetVersionId,
        Guid createdByUserId,
        DateTimeOffset now)
    {
        var dashboard = new Dashboard
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            DatasetVersionId = datasetVersionId,
            Title = plan.Title,
            Subtitle = plan.Subtitle,
            PrimaryTemporalDimensionKey = plan.PrimaryTemporalDimensionId,
            Status = DashboardStatus.Draft,
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            VersionNumber = 1,
            UpdatedAt = now,
            UpdatedByUserId = createdByUserId,
        };

        var sectionOrdinal = 0;
        foreach (var section in plan.Sections)
        {
            var mappedSection = new DashboardSectionEntity
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DashboardId = dashboard.Id,
                Ordinal = sectionOrdinal++,
                Title = section.Title,
                Description = section.Description,
            };

            var widgetOrdinal = 0;
            foreach (var widget in section.Widgets)
            {
                var mappedWidget = new DashboardWidgetEntity
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organizationId,
                    DashboardSectionId = mappedSection.Id,
                    Ordinal = widgetOrdinal++,
                    Title = widget.Title,
                    Kind = widget.Kind.ToString(),
                    DimensionKey = widget.DimensionId,
                    Rationale = widget.Rationale,
                };

                var metricOrdinal = 0;
                foreach (var metricId in widget.MetricIds)
                {
                    mappedWidget.Metrics.Add(new WidgetMetric
                    {
                        OrganizationId = organizationId,
                        WidgetId = mappedWidget.Id,
                        MetricKey = metricId,
                        Ordinal = metricOrdinal++,
                    });
                }

                var series = widgetSeries.FirstOrDefault(s => s.WidgetId == widget.Id);
                if (series is not null)
                {
                    var valueOrdinal = 0;
                    foreach (var point in series.Points)
                    {
                        mappedWidget.Values.Add(new WidgetDataPointEntity
                        {
                            Id = Guid.CreateVersion7(),
                            OrganizationId = organizationId,
                            WidgetId = mappedWidget.Id,
                            MetricKey = point.MetricKey,
                            DimensionValue = point.DimensionValue,
                            PeriodStart = point.PeriodStart,
                            Value = point.Value,
                            RecordCount = point.RecordCount,
                            Ordinal = valueOrdinal++,
                        });
                    }
                }

                mappedSection.Widgets.Add(mappedWidget);
            }

            dashboard.Sections.Add(mappedSection);
        }

        var filterOrdinal = 0;
        foreach (var filter in plan.Filters)
        {
            dashboard.Filters.Add(new DashboardFilterEntity
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DashboardId = dashboard.Id,
                Ordinal = filterOrdinal++,
                Label = filter.Label,
                DimensionKey = filter.DimensionId,
                MetricKey = filter.MetricId,
                Control = filter.Control,
                IsGlobal = filter.IsGlobal,
            });
        }

        var insightOrdinal = 0;
        foreach (var insight in plan.Insights)
        {
            dashboard.Insights.Add(new DashboardInsightEntity
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organizationId,
                DashboardId = dashboard.Id,
                Ordinal = insightOrdinal++,
                Title = insight.Title,
                Detail = insight.Detail,
                Severity = insight.Severity.ToString(),
            });
        }

        return dashboard;
    }
}
