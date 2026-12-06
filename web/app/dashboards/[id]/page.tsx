"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { WidgetCard } from "@/components/WidgetCard";
import { api, errorMessage, useSession } from "@/lib/api";
import { formatDateTime } from "@/lib/format";
import type { Dashboard, Revision } from "@/lib/types";

const EDIT_ROLES = ["Owner", "Administrator", "DataAdministrator", "Analyst", "DashboardEditor"];

export default function DashboardPage() {
  const params = useParams<{ id: string }>();
  const session = useSession();
  const [dashboard, setDashboard] = useState<Dashboard | null>(null);
  const [revisions, setRevisions] = useState<Revision[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState(false);

  const canEdit = session ? EDIT_ROLES.includes(session.role) : false;

  const load = useCallback(async () => {
    if (!params.id) {
      return;
    }

    const [detail, revisionList] = await Promise.all([
      api<Dashboard>(`/dashboards/${params.id}`),
      api<Revision[]>(`/dashboards/${params.id}/revisions`),
    ]);
    setDashboard(detail);
    setRevisions(revisionList);
  }, [params.id]);

  useEffect(() => {
    if (!session) {
      return;
    }

    load().catch((caught) => setError(errorMessage(caught)));
  }, [session, load]);

  async function act(action: () => Promise<void>) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await action();
      await load();
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  async function saveEdit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!dashboard) {
      return;
    }

    const form = new FormData(event.currentTarget);
    const sections = dashboard.sections.map((section) => ({
      sectionId: section.id,
      title: String(form.get(`section-${section.id}`) ?? section.title),
    }));

    await act(async () => {
      await api(`/dashboards/${dashboard.id}`, {
        method: "PATCH",
        body: {
          title: form.get("title"),
          subtitle: form.get("subtitle"),
          sections,
        },
      });
      setEditing(false);
      setNotice("Dashboard updated. A new version was recorded.");
    });
  }

  return (
    <AppShell
      title={dashboard?.title ?? "Dashboard"}
      subtitle={dashboard?.subtitle}
      actions={
        dashboard ? (
          <>
            {canEdit && !editing ? (
              <button className="button secondary" onClick={() => setEditing(true)}>
                Edit
              </button>
            ) : null}
            {canEdit ? (
              dashboard.status === "Published" ? (
                <button
                  className="button secondary"
                  disabled={busy}
                  onClick={() => act(async () => api(`/dashboards/${dashboard.id}/unpublish`, { method: "POST" }))}
                >
                  Unpublish
                </button>
              ) : (
                <button
                  className="button"
                  disabled={busy}
                  onClick={() => act(async () => api(`/dashboards/${dashboard.id}/publish`, { method: "POST" }))}
                >
                  Publish
                </button>
              )
            ) : null}
          </>
        ) : null
      }
    >
      {error ? <div className="alert error" style={{ marginBottom: 14 }}>{error}</div> : null}
      {notice ? <div className="alert success" style={{ marginBottom: 14 }}>{notice}</div> : null}
      {!dashboard && !error ? <p className="muted">Loading dashboard…</p> : null}

      {dashboard ? (
        <>
          <div className="row" style={{ marginBottom: 18 }}>
            <span className={`badge ${dashboard.status === "Published" ? "published" : "draft"}`}>
              {dashboard.status}
            </span>
            <span className="badge neutral">v{dashboard.versionNumber}</span>
            <span className="small muted">Created {formatDateTime(dashboard.createdAt)}</span>
            {dashboard.publishedAt ? (
              <span className="small muted">Published {formatDateTime(dashboard.publishedAt)}</span>
            ) : null}
          </div>

          {editing ? (
            <form className="card stack" onSubmit={saveEdit} style={{ marginBottom: 18 }}>
              <h2>Edit presentation</h2>
              <p className="small muted">
                Metric and dimension references are fixed to the dataset version, so editing cannot
                change the numbers. Titles and descriptions are versioned.
              </p>
              <div className="form-grid">
                <div className="field">
                  <label htmlFor="title">Title</label>
                  <input id="title" name="title" defaultValue={dashboard.title} maxLength={200} required />
                </div>
                <div className="field">
                  <label htmlFor="subtitle">Subtitle</label>
                  <input id="subtitle" name="subtitle" defaultValue={dashboard.subtitle} maxLength={1000} />
                </div>
              </div>

              <div className="form-grid">
                {dashboard.sections.map((section) => (
                  <div className="field" key={section.id}>
                    <label htmlFor={`section-${section.id}`}>Section: {section.title}</label>
                    <input
                      id={`section-${section.id}`}
                      name={`section-${section.id}`}
                      defaultValue={section.title}
                      maxLength={200}
                      required
                    />
                  </div>
                ))}
              </div>

              <div className="row">
                <button className="button" type="submit" disabled={busy}>
                  {busy ? "Saving…" : "Save new version"}
                </button>
                <button className="button secondary" type="button" onClick={() => setEditing(false)}>
                  Cancel
                </button>
              </div>
            </form>
          ) : null}

          {dashboard.sections.map((section) => (
            <section key={section.id} style={{ marginBottom: 26 }}>
              <div className="row between" style={{ marginBottom: 12 }}>
                <div>
                  <h2>{section.title}</h2>
                  {section.description ? <p className="small muted">{section.description}</p> : null}
                </div>
              </div>
              <div className="widget-grid">
                {section.widgets.map((widget) => (
                  <WidgetCard key={widget.id} widget={widget} />
                ))}
              </div>
            </section>
          ))}

          <div className="grid cols-2">
            <div className="card">
              <h2>Insights</h2>
              <p className="small muted" style={{ margin: "6px 0 14px" }}>
                Generated from the profile with the same aggregation engine that produced the widgets.
              </p>
              <div className="stack">
                {dashboard.insights.length === 0 ? (
                  <p className="muted small">No insights were recorded for this dataset.</p>
                ) : (
                  dashboard.insights.map((insight) => (
                    <div className={`insight ${insight.severity}`} key={insight.ordinal}>
                      <h4>{insight.title}</h4>
                      <p>{insight.detail}</p>
                    </div>
                  ))
                )}
              </div>
            </div>

            <div className="stack">
              <div className="card">
                <h2>Filters</h2>
                <div className="stack" style={{ marginTop: 12 }}>
                  {dashboard.filters.length === 0 ? (
                    <p className="muted small">No filters were proposed for this dataset.</p>
                  ) : (
                    dashboard.filters.map((filter) => (
                      <div className="row between small" key={filter.ordinal}>
                        <span>{filter.label}</span>
                        <span className="badge neutral">{filter.control}</span>
                      </div>
                    ))
                  )}
                </div>
              </div>

              <div className="card">
                <h2>Version history</h2>
                <p className="small muted" style={{ margin: "6px 0 12px" }}>
                  Each save, publish or restore records an immutable snapshot.
                </p>
                <div className="revision-list">
                  {revisions.length === 0 ? (
                    <p className="muted small">No edits yet. This is the generated draft.</p>
                  ) : (
                    revisions.map((revision) => (
                      <div className="revision" key={revision.versionNumber}>
                        <span>
                          <strong>v{revision.versionNumber}</strong>
                          {revision.isPublished ? <span className="badge published" style={{ marginLeft: 8 }}>Published</span> : null}
                          <div className="small muted">{formatDateTime(revision.createdAt)}</div>
                        </span>
                        {canEdit ? (
                          <button
                            className="button ghost small"
                            disabled={busy}
                            onClick={() =>
                              act(async () => {
                                await api(`/dashboards/${dashboard.id}/revisions/${revision.versionNumber}/restore`, {
                                  method: "POST",
                                });
                                setNotice(`Restored version ${revision.versionNumber} as a new version.`);
                              })
                            }
                          >
                            Restore
                          </button>
                        ) : null}
                      </div>
                    ))
                  )}
                </div>
              </div>
            </div>
          </div>
        </>
      ) : null}
    </AppShell>
  );
}
