"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { api, errorMessage, useSession } from "@/lib/api";
import { formatDateTime } from "@/lib/format";
import type { ImportJob, ImportResult } from "@/lib/types";

type DatasetSummary = {
  id: string;
  name: string;
  sourceFileName: string;
};

export default function ImportsPage() {
  const session = useSession();
  const [jobs, setJobs] = useState<ImportJob[] | null>(null);
  const [datasets, setDatasets] = useState<DatasetSummary[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);
  const [busy, setBusy] = useState(false);
  const formRef = useRef<HTMLFormElement>(null);

  async function load() {
    const [jobList, datasetList] = await Promise.all([
      api<ImportJob[]>("/imports?take=25"),
      api<DatasetSummary[]>("/datasets"),
    ]);
    setJobs(jobList);
    setDatasets(datasetList);
  }

  useEffect(() => {
    if (!session) {
      return;
    }

    load().catch((caught) => setError(errorMessage(caught)));
  }, [session]);

  async function upload(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    setResult(null);

    const form = new FormData(event.currentTarget);
    const file = form.get("file");
    if (!(file instanceof File) || file.size === 0) {
      setError("Choose a .csv, .xlsx or .xls workbook first.");
      setBusy(false);
      return;
    }

    const body = new FormData();
    body.set("file", file);
    const datasetId = form.get("datasetId");
    if (typeof datasetId === "string" && datasetId) {
      body.set("datasetId", datasetId);
    }

    try {
      const imported = await api<ImportResult>("/imports", {
        method: "POST",
        body,
      });
      setResult(imported);
      formRef.current?.reset();
      await load();
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  return (
    <AppShell
      title="Imports"
      subtitle="Upload a workbook to profile it and generate a dashboard. Re-importing into an existing dataset creates a new immutable version; the old one stays intact."
    >
      <div className="grid cols-2">
        <div className="card">
          <h2>New import</h2>
          <p className="small muted" style={{ margin: "6px 0 16px" }}>
            Maximum 250,000 rows and 64 MB per file. The first worksheet with data is analysed unless
            you target an existing dataset.
          </p>

          <form className="stack upload" ref={formRef} onSubmit={upload}>
            <div className="field">
              <label htmlFor="file">Workbook</label>
              <input id="file" name="file" type="file" accept=".csv,.xlsx,.xls" required />
            </div>

            <div className="field">
              <label htmlFor="datasetId">Add as a new version of (optional)</label>
              <select id="datasetId" name="datasetId" defaultValue="">
                <option value="">Create a new dataset</option>
                {datasets.map((dataset) => (
                  <option key={dataset.id} value={dataset.id}>
                    {dataset.name}
                  </option>
                ))}
              </select>
            </div>

            {error ? <div className="alert error">{error}</div> : null}

            {result ? (
              <div className="alert success">
                Imported version {result.versionNumber}.{" "}
                <Link href={`/dashboards/${result.dashboardId}`}>Open the generated dashboard</Link>.
              </div>
            ) : null}

            <button className="button" type="submit" disabled={busy}>
              {busy ? "Analysing…" : "Analyse and persist"}
            </button>
          </form>
        </div>

        <div className="card">
          <h2>Recent imports</h2>
          <p className="small muted" style={{ margin: "6px 0 16px" }}>
            Every attempt is recorded, including failures and their reason.
          </p>

          {jobs === null ? <p className="muted small">Loading…</p> : null}
          {jobs?.length === 0 ? <p className="muted small">No imports yet.</p> : null}

          {jobs && jobs.length > 0 ? (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>File</th>
                    <th>Status</th>
                    <th>When</th>
                  </tr>
                </thead>
                <tbody>
                  {jobs.map((job) => (
                    <tr key={job.id}>
                      <td>
                        {job.dashboardId ? (
                          <Link href={`/dashboards/${job.dashboardId}`}>{job.fileName}</Link>
                        ) : (
                          job.fileName
                        )}
                        {job.errorMessage ? (
                          <div className="small" style={{ color: "var(--danger)" }}>
                            {job.errorMessage}
                          </div>
                        ) : null}
                      </td>
                      <td>
                        <span className={`badge ${job.status === "Completed" ? "published" : job.status === "Failed" ? "draft" : "neutral"}`}>
                          {job.status}
                        </span>
                      </td>
                      <td className="small muted">{formatDateTime(job.createdAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </div>
      </div>
    </AppShell>
  );
}
