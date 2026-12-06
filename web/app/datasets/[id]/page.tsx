"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { api, errorMessage, useSession } from "@/lib/api";
import { formatDateTime } from "@/lib/format";
import type { DashboardSummary, DatasetDetail } from "@/lib/types";

export default function DatasetPage() {
  const params = useParams<{ id: string }>();
  const session = useSession();
  const [dataset, setDataset] = useState<DatasetDetail | null>(null);
  const [dashboards, setDashboards] = useState<DashboardSummary[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!session || !params.id) {
      return;
    }

    Promise.all([
      api<DatasetDetail>(`/datasets/${params.id}`),
      api<DashboardSummary[]>("/dashboards"),
    ])
      .then(([detail, dashboardList]) => {
        setDataset(detail);
        setDashboards(dashboardList);
      })
      .catch((caught) => setError(errorMessage(caught)));
  }, [session, params.id]);

  return (
    <AppShell
      title={dataset?.name ?? "Dataset"}
      subtitle={dataset ? `Source file: ${dataset.sourceFileName}` : undefined}
      actions={
        <Link className="button secondary" href="/imports">
          New version
        </Link>
      }
    >
      {error ? <div className="alert error">{error}</div> : null}
      {!dataset && !error ? <p className="muted">Loading dataset…</p> : null}

      {dataset ? (
        <>
          <div className="grid cols-3" style={{ marginBottom: 16 }}>
            <div className="card">
              <div className="stat-label">Versions</div>
              <div className="stat">{dataset.versions.length}</div>
            </div>
            <div className="card">
              <div className="stat-label">Latest rows</div>
              <div className="stat">{dataset.versions[0]?.rowCount.toLocaleString() ?? "—"}</div>
            </div>
            <div className="card">
              <div className="stat-label">Latest quality score</div>
              <div className="stat">{dataset.versions[0]?.qualityScore ?? "—"}</div>
              <div className="small muted">Out of 100, methodology stored with the version</div>
            </div>
          </div>

          <div className="card">
            <h2>Version history</h2>
            <p className="small muted" style={{ margin: "6px 0 14px" }}>
              Each version is an immutable snapshot: re-uploading cannot change numbers a dashboard
              was generated from.
            </p>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Version</th>
                    <th>Sheet</th>
                    <th>Rows</th>
                    <th>Columns</th>
                    <th>Quality</th>
                    <th>Created</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {dataset.versions.map((version) => {
                    const dashboard = dashboards.find((d) => d.datasetVersionId === version.id);
                    return (
                      <tr key={version.id}>
                        <td>
                          <strong>v{version.versionNumber}</strong>
                        </td>
                        <td>{version.sheetName}</td>
                        <td>{version.rowCount.toLocaleString()}</td>
                        <td>{version.columnCount}</td>
                        <td>{version.qualityScore}</td>
                        <td className="small muted">{formatDateTime(version.createdAt)}</td>
                        <td style={{ textAlign: "right" }}>
                          {dashboard ? (
                            <Link className="button ghost small" href={`/dashboards/${dashboard.id}`}>
                              Dashboard
                            </Link>
                          ) : (
                            <span className="small muted">No dashboard</span>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>
        </>
      ) : null}
    </AppShell>
  );
}
