"use client";

import type { DashboardWidget, WidgetValue } from "@/lib/types";
import { formatNumber } from "@/lib/format";

const COLORS = ["#6d63ff", "#38bdf8", "#34d399", "#fbbf24", "#f472b6", "#a78bfa", "#fb923c"];

export function metricLabel(key: string): string {
  return key
    .replace(/^metric:/, "")
    .replace(/:(sum|average|median|min|max|count|distinctcount)$/i, "")
    .split(":")
    .filter(Boolean)
    .map((part) => part.replace(/[-_]/g, " "))
    .join(" · ");
}

type Point = { label: string; value: number };

function primaryMetric(widget: DashboardWidget): string | null {
  const withValues = widget.metricKeys.find((key) => widget.values.some((v) => v.metricKey === key));
  return withValues ?? widget.metricKeys[0] ?? null;
}

function pointsFor(widget: DashboardWidget, metricKey: string): Point[] {
  return widget.values
    .filter((v) => v.metricKey === metricKey && (v.dimensionValue !== null || v.periodStart === null))
    .sort((a, b) => {
      if (a.periodStart && b.periodStart) {
        return a.periodStart.localeCompare(b.periodStart);
      }

      return b.value - a.value;
    })
    .map((v) => ({ label: v.dimensionValue ?? "Total", value: v.value }));
}

function kpiValues(widget: DashboardWidget): WidgetValue[] {
  return widget.metricKeys
    .map((key) => widget.values.find((v) => v.metricKey === key && v.dimensionValue === null))
    .filter((v): v is WidgetValue => Boolean(v));
}

function BarChart({ points }: { points: Point[] }) {
  const max = Math.max(...points.map((p) => Math.abs(p.value)), 1);

  return (
    <div className="bars">
      {points.slice(0, 10).map((point) => (
        <div className="bar-row" key={point.label}>
          <span className="bar-label" title={point.label}>
            {point.label}
          </span>
          <span className="bar-track">
            <span
              className="bar-fill"
              style={{ width: `${Math.max(2, (Math.abs(point.value) / max) * 100)}%` }}
            />
          </span>
          <span className="bar-value">{formatNumber(point.value, true)}</span>
        </div>
      ))}
    </div>
  );
}

function LineChart({ points, area }: { points: Point[]; area: boolean }) {
  if (points.length < 2) {
    return <BarChart points={points} />;
  }

  const width = 320;
  const height = 130;
  const padding = 6;
  const values = points.map((p) => p.value);
  const min = Math.min(...values);
  const max = Math.max(...values);
  const span = max - min || 1;

  const coordinates = points.map((point, index) => {
    const x = padding + (index / (points.length - 1)) * (width - padding * 2);
    const y = height - padding - ((point.value - min) / span) * (height - padding * 2);
    return { x, y };
  });

  const path = coordinates.map((c) => `${c.x.toFixed(1)},${c.y.toFixed(1)}`).join(" ");
  const areaPath = `M${coordinates[0].x},${height - padding} L${path.replace(/ /g, " L")} L${coordinates[coordinates.length - 1].x},${height - padding} Z`;

  return (
    <>
      <svg className="chart-svg" viewBox={`0 0 ${width} ${height}`} role="img" aria-label="Trend chart">
        {area ? <path d={areaPath} fill="rgba(109, 99, 255, 0.14)" stroke="none" /> : null}
        <polyline points={path} fill="none" stroke="#6d63ff" strokeWidth="2.5" strokeLinejoin="round" />
        {coordinates.map((c, index) => (
          <circle key={index} cx={c.x} cy={c.y} r="2.8" fill="#6d63ff" />
        ))}
      </svg>
      <div className="row between small muted">
        <span>{points[0].label}</span>
        <span>{points[points.length - 1].label}</span>
      </div>
    </>
  );
}

function Donut({ points }: { points: Point[] }) {
  const total = points.reduce((sum, p) => sum + Math.max(p.value, 0), 0) || 1;
  const radius = 52;
  const circumference = 2 * Math.PI * radius;
  let offset = 0;

  return (
    <>
      <svg className="chart-svg" viewBox="0 0 140 140" style={{ maxHeight: 170 }} role="img" aria-label="Composition chart">
        <circle cx="70" cy="70" r={radius} fill="none" stroke="#f0f1f8" strokeWidth="18" />
        {points.slice(0, 6).map((point, index) => {
          const share = Math.max(point.value, 0) / total;
          const dash = share * circumference;
          const circle = (
            <circle
              key={point.label}
              cx="70"
              cy="70"
              r={radius}
              fill="none"
              stroke={COLORS[index % COLORS.length]}
              strokeWidth="18"
              strokeDasharray={`${dash} ${circumference - dash}`}
              strokeDashoffset={-offset}
              transform="rotate(-90 70 70)"
            />
          );
          offset += dash;
          return circle;
        })}
        <text x="70" y="74" textAnchor="middle" fontSize="15" fontWeight="700" fill="#14172b">
          {formatNumber(total, true)}
        </text>
      </svg>
      <div className="legend">
        {points.slice(0, 6).map((point, index) => (
          <span key={point.label}>
            <i className="dot" style={{ background: COLORS[index % COLORS.length] }} />
            {point.label} · {Math.round((Math.max(point.value, 0) / total) * 100)}%
          </span>
        ))}
      </div>
    </>
  );
}

function TableWidget({ widget }: { widget: DashboardWidget }) {
  const labels = Array.from(
    new Set(widget.values.filter((v) => v.dimensionValue).map((v) => v.dimensionValue as string)),
  ).slice(0, 12);
  const metrics = widget.metricKeys.filter((key) => widget.values.some((v) => v.metricKey === key));

  if (labels.length === 0) {
    return <BarChart points={pointsFor(widget, primaryMetric(widget) ?? "")} />;
  }

  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Category</th>
            {metrics.map((key) => (
              <th key={key}>{metricLabel(key)}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {labels.map((label) => (
            <tr key={label}>
              <td>{label}</td>
              {metrics.map((key) => {
                const value = widget.values.find(
                  (v) => v.metricKey === key && v.dimensionValue === label,
                );
                return <td key={key}>{value ? formatNumber(value.value) : "—"}</td>;
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function WidgetCard({ widget }: { widget: DashboardWidget }) {
  const metricKey = primaryMetric(widget);
  const points = metricKey ? pointsFor(widget, metricKey) : [];
  const kpis = kpiValues(widget);
  const isKpi = widget.kind === "Kpi" || kpis.length > 0;
  const isTable = widget.kind === "Table";
  const isDonut = widget.kind === "Donut" || widget.kind === "Pie";
  const isLine = widget.kind === "Line" || widget.kind === "Area";

  return (
    <article className="widget">
      <div className="widget-header">
        <div>
          <div className="widget-title">{widget.title}</div>
          {metricKey && !isKpi ? <div className="small muted">{metricLabel(metricKey)}</div> : null}
        </div>
        <span className="badge neutral">{widget.kind}</span>
      </div>

      {isKpi ? (
        <div className="stack" style={{ gap: 10, marginTop: "auto" }}>
          {kpis.slice(0, 3).map((value) => (
            <div key={value.metricKey}>
              <div className="kpi-metric">{metricLabel(value.metricKey)}</div>
              <div className="kpi-value">{formatNumber(value.value, true)}</div>
            </div>
          ))}
          <div className="widget-rationale">{widget.rationale}</div>
        </div>
      ) : (
        <>
          {isTable ? (
            <TableWidget widget={widget} />
          ) : isDonut ? (
            <Donut points={points} />
          ) : isLine ? (
            <LineChart points={points} area={widget.kind === "Area"} />
          ) : (
            <BarChart points={points} />
          )}
          <div className="widget-rationale">{widget.rationale}</div>
        </>
      )}
    </article>
  );
}
