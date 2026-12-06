"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { api, errorMessage, useSession } from "@/lib/api";
import { formatDate, formatDateTime } from "@/lib/format";
import type { DashboardSummary, ImportJob } from "@/lib/types";

type DatasetSummary = {
  id: string;
  name: string;
  sourceFileName: string;
  createdAt: string;
  updatedAt: string;
};

export default function DashboardsPage() {
  const session = useSession();
  const [dashboards, setDashboards] = useState<DashboardSummary[] | null>(null);
  const [datasets, setDatasets] = useState<DatasetSummary[]>([]);
  const [imports, setImports] = useState<ImportJob[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!session) {
      return;
    }

    Promise.all([
      api<DashboardSummary[]>("/dashboards"),
      api<DatasetSummary[]>("/datasets"),
      api<ImportJob[]>("/imports?take=5"),
    ])
      .then(([dashboardList, datasetList, importList]) => {
        setDashboards(dashboardList);
        setDatasets(datasetList);
        setImports(importList);
      })
      .catch((caught) => setError(errorMessage(caught)));
  }, [session]);

  const published = dashboards?.filter((d) => d.status === "Published").length ?? 0;

  return (
    <AppShell
      title="Dashboards"
      subtitle="Every dashboard is generated from an immutable dataset version. Open one to review the numbers, edit its presentation, or publish it."
      actions={
        <Link className="button" href="/imports">
          Import a workbook
        </Link>
      }
    >
      {error ? <div className="alert error">{error}</div> : null}

      <div className="grid cols-3" style={{ marginBottom: 20 }}>
        <div className="card">
          <div className="stat-label">Dashboards</div>
          <div className="stat">{dashboards?.length ?? "—"}</div>
          <div className="small muted">{published} published</div>
        </div>
        <div className="card">
          <div className="stat-label">Datasets</div>
          <div className="stat">{datasets.length}</div>
          <div className="small muted">Immutable versions with full profiles</div>
        </div>
        <div className="card">
          <div className="stat-label">Latest import</div>
          <div className="stat" style={{ fontSize: 20 }}>
            {imports[0] ? formatDateTime(imports[0].createdAt) : "—"}
          </div>
          <div className="small muted">{imports[0]?.fileName ?? "No imports yet"}</div>
        </div>
      </div>

      {dashboards === null ? <p className="muted">Loading dashboards…</p> : null}

      {dashboards?.length === 0 ? (
        <div className="empty">
          <h3>No dashboards yet</h3>
          <p className="small" style={{ margin: "8px 0 18px" }}>
            Import a CSV or Excel workbook. ExChart profiles it, builds a semantic model and drafts a
            dashboard from what the data supports.
          </p>
          <Link className="button" href="/imports">
            Import your first workbook
          </Link>
        </div>
      ) : null}

      {dashboards && dashboards.length > 0 ? (
        <div className="card table-wrap">
          <table>
            <thead>
              <tr>
                <th>Dashboard</th>
                <th>Status</th>
                <th>Version</th>
                <th>Created</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {dashboards.map((dashboard) => (
                <tr key={dashboard.id}>
                  <td>
                    <Link href={`/dashboards/${dashboard.id}`}>
                      <strong>{dashboard.title}</strong>
                    </Link>
                    <div className="small muted">{dashboard.subtitle}</div>
                  </td>
                  <td>
                    <span className={`badge ${dashboard.status === "Published" ? "published" : "draft"}`}>
                      {dashboard.status}
                    </span>
                  </td>
                  <td>v{dashboard.versionNumber}</td>
                  <td className="small muted">{formatDate(dashboard.createdAt)}</td>
                  <td style={{ textAlign: "right" }}>
                    <Link className="button secondary small" href={`/dashboards/${dashboard.id}`}>
                      Open
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}

      {datasets.length > 0 ? (
        <div className="card" style={{ marginTop: 16 }}>
          <div className="row between" style={{ marginBottom: 12 }}>
            <h2>Datasets</h2>
            <span className="small muted">{datasets.length} total</span>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Source file</th>
                  <th>Updated</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {datasets.slice(0, 8).map((dataset) => (
                  <tr key={dataset.id}>
                    <td>
                      <Link href={`/datasets/${dataset.id}`}>{dataset.name}</Link>
                    </td>
                    <td className="small muted">{dataset.sourceFileName}</td>
                    <td className="small muted">{formatDate(dataset.updatedAt)}</td>
                    <td style={{ textAlign: "right" }}>
                      <Link className="button ghost small" href={`/datasets/${dataset.id}`}>
                        Details
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ) : null}
    </AppShell>
  );
}
