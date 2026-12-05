# Analytics engine

Status: implemented for the in-memory engine. Aggregation semantics live in exactly one place,
`AggregationEngine`, and are reused by the planner, insights and (later) the assistant.

## 1. Semantic type resolution

| Physical type | Semantics assigned |
| --- | --- |
| Date / DateTime | `Temporal` |
| Boolean | `Categorical` |
| Text | `Identifier` when the name is id-like; `Geographic` when the name is geographic and cardinality <= 500; otherwise `Categorical` |
| Integer / Decimal | `Identifier` when the name is id-like; `Percentage` when a `%` was seen or the name mentions percent/margin/rate/ratio; `Currency` when a currency symbol was seen or the name mentions revenue/sales/amount/price/cost/profit; `Quantity` for qty/units/volume; otherwise unclassified |

Id-like name vocabulary includes `id`, `key`, `sku`, `guid`, names ending in `id`, `no`, `code`,
`number`, and invoice/order references. Column-name vocabulary is centralised in
`Profiling/SemanticHints.cs` so rules are reviewable and testable.

## 2. Metrics

A metric is only emitted when the column type supports the aggregation:

| Condition | Metric |
| --- | --- |
| Currency column whose name is revenue-like | Sum, unit currency |
| Currency column whose name is cost-like | Sum, unit currency |
| Column named profit | Sum, unit currency |
| Revenue and cost both present, no profit column | `Profit = Revenue - Cost` (structured expression) |
| Profit and revenue present | `Profit Margin = Profit / Revenue` (division by zero yields empty) |
| Price column | Average |
| Percentage column | Average — percentages are never summed |
| Quantity column | Sum |
| Age/score/duration-like numbers | Average |
| Other numeric columns | Sum (signs preserved) |
| Up to two identifier columns, customers first | DistinctCount |

At most eight metrics are emitted. Counting orders or customers uses `DISTINCTCOUNT`, never row
count, and identifier columns are never summed. The derived metrics reference metric ids through
`MetricExpression`, so dependencies are explicit and division by zero is structural rather than a
special case.

## 3. Dimensions

Selected in this order: date columns, geographic columns (cardinality 2-500), categorical columns
(cardinality 2-60, closest to ten values first), and year-like integers. At most six dimensions;
identifiers, single-value columns and very high-cardinality attributes are excluded because
grouping by them is unreadable and misleading.

## 4. Aggregation correctness

- `Sum`, `Average`, `Median`, `Min`, `Max` recompute over the rows in each group; no average of
  averages is used.
- `DistinctCount` counts distinct non-null values within the group.
- Calculated metrics recompute their operands for the group, so a margin is not the average of row
  margins.
- Empty inputs return empty values; a zero divisor returns empty. Missing data is never zero.
- Monthly series group by UTC year-month and are ordered ascending, capped at 24 periods for chart
  readability.

## 5. Visualization selection

| Purpose | Rule | Chart |
| --- | --- | --- |
| Headline values | metric produces a value | KPI card (up to six) |
| Trend | date dimension spanning >= 2 months | line, monthly |
| Ranked comparison | breakdown dimension with >= 2 groups | vertical bar for <= 8 groups, otherwise horizontal bar |
| Part-to-whole | 3-8 groups, all non-negative | donut |
| Spread | measure column with >= 20 values | histogram |
| Verification | at least two metrics and a dimension | table of category totals |

Only sections whose preconditions hold are emitted. Each omission is written to
`Dashboard.OmittedSections`, e.g. no date column, too many categories for composition, or no
additive measure. Pie charts are never used for ranking, and no chart is chosen for decoration.

## 6. Insights

Insights are deterministic and computed from the same aggregates the dashboard renders:

- **Concentration** — top group's share of the total, reported when >= 35% across >= 3 groups.
- **Month-over-month change** — last versus previous month, percent change with sign.
- **Strongest month** — the period with the highest value.
- **Date coverage** — earliest and latest dates plus distinct days.
- **Customer base** — distinct entity count when a customer/client identifier metric exists.
- **Data quality** — score and count of warnings/errors when any exist.

At most five insights are returned. The AI assistant milestone will consume these aggregates; it
will not compute numbers of its own.

## 7. Known limitations (deliberate)

- Anomaly detection and forecasting are not implemented; the planner records that omission.
- Geographic charts are not yet generated from the geographic dimension; the dimension is modelled
  and filtered, but map rendering is pending.
- In-memory execution caps at 250,000 rows; the DuckDB stage will lift this.
- The scoring heuristic favours precision over recall: a numeric column with one malformed value
  becomes text with a warning rather than silently dropping the bad row.
