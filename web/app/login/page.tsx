"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { api, errorMessage, readSession, writeSession } from "@/lib/api";
import type { Session } from "@/lib/types";

type Mode = "login" | "register";

export default function LoginPage() {
  const router = useRouter();
  const [mode, setMode] = useState<Mode>("login");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (readSession()) {
      router.replace("/");
    }
  }, [router]);

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setBusy(true);

    const form = new FormData(event.currentTarget);

    try {
      const path = mode === "login" ? "/auth/login" : "/auth/register";
      const payload =
        mode === "login"
          ? {
              email: form.get("email"),
              password: form.get("password"),
            }
          : {
              email: form.get("email"),
              displayName: form.get("displayName"),
              password: form.get("password"),
              organizationName: form.get("organizationName"),
              organizationSlug: form.get("organizationSlug") || null,
            };

      const session = await api<Session>(path, { method: "POST", body: payload, auth: false });
      writeSession(session);
      router.replace("/");
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="auth-layout">
      <section className="auth-hero">
        <div className="row" style={{ gap: 10, fontWeight: 700, fontSize: 20 }}>
          <span className="brand-mark">E</span> ExChart
        </div>

        <div>
          <span className="eyebrow" style={{ color: "#a5a0ff" }}>
            Business intelligence
          </span>
          <h2>Every number traced back to the row it came from.</h2>
          <ul>
            <li>Upload a spreadsheet and get a profiled dataset, not a black box.</li>
            <li>Dashboards are generated from what the data can actually support.</li>
            <li>Published versions are immutable and auditable.</li>
          </ul>
        </div>

        <p className="small" style={{ color: "#8f95b5" }}>
          Tenant-isolated by design. Your organisation only ever sees its own data.
        </p>
      </section>

      <section className="auth-panel">
        <div className="auth-card card">
          <div className="tabs">
            <button className={mode === "login" ? "active" : ""} onClick={() => setMode("login")}>
              Sign in
            </button>
            <button className={mode === "register" ? "active" : ""} onClick={() => setMode("register")}>
              Create account
            </button>
          </div>

          <h2>{mode === "login" ? "Welcome back" : "Start a workspace"}</h2>
          <p className="muted small" style={{ margin: "6px 0 20px" }}>
            {mode === "login"
              ? "Sign in to your organisation's workspace."
              : "The account you create becomes the owner of a new organisation."}
          </p>

          <form className="stack" onSubmit={submit}>
            {mode === "register" ? (
              <div className="field">
                <label htmlFor="displayName">Your name</label>
                <input id="displayName" name="displayName" required minLength={2} autoComplete="name" />
              </div>
            ) : null}

            <div className="field">
              <label htmlFor="email">Work email</label>
              <input id="email" name="email" type="email" required autoComplete="email" />
            </div>

            <div className="field">
              <label htmlFor="password">Password</label>
              <input
                id="password"
                name="password"
                type="password"
                required
                minLength={12}
                autoComplete={mode === "login" ? "current-password" : "new-password"}
              />
            </div>

            {mode === "register" ? (
              <>
                <div className="field">
                  <label htmlFor="organizationName">Organisation name</label>
                  <input id="organizationName" name="organizationName" required maxLength={200} />
                </div>
                <div className="field">
                  <label htmlFor="organizationSlug">Organisation handle (optional)</label>
                  <input id="organizationSlug" name="organizationSlug" placeholder="acme-analytics" />
                </div>
              </>
            ) : null}

            {error ? <div className="alert error">{error}</div> : null}

            <button className="button" type="submit" disabled={busy}>
              {busy ? "Working…" : mode === "login" ? "Sign in" : "Create account"}
            </button>
          </form>

          <p className="small muted" style={{ marginTop: 18 }}>
            {mode === "login" ? (
              <>
                Forgot your password? <Link href="/reset-password">Request a reset link</Link>.
              </>
            ) : (
              "We will email a confirmation link after the account is created."
            )}
          </p>
        </div>
      </section>
    </div>
  );
}
