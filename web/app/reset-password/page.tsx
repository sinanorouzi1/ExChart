"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { api, errorMessage } from "@/lib/api";

function ResetPassword() {
  const params = useSearchParams();
  const token = params.get("token");
  const [status, setStatus] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function requestLink(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError(null);

    const email = new FormData(event.currentTarget).get("email");

    try {
      await api("/auth/password-reset/request", {
        method: "POST",
        body: { email },
        auth: false,
      });
      setStatus("If that address belongs to an account, a reset link has been sent.");
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  async function confirmReset(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    setError(null);

    const password = new FormData(event.currentTarget).get("password");

    try {
      await api("/auth/password-reset/confirm", {
        method: "POST",
        body: { token, newPassword: password },
        auth: false,
      });
      setStatus("Your password has been changed. You can sign in now.");
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="auth-panel" style={{ minHeight: "100vh" }}>
      <div className="auth-card card">
        <h2>{token ? "Choose a new password" : "Reset your password"}</h2>
        <p className="muted small" style={{ margin: "6px 0 20px" }}>
          {token
            ? "This link can be used once. All existing sessions will be signed out."
            : "Enter your account email and we will send a single-use reset link."}
        </p>

        <form className="stack" onSubmit={token ? confirmReset : requestLink}>
          {token ? (
            <div className="field">
              <label htmlFor="password">New password</label>
              <input id="password" name="password" type="password" required minLength={12} autoComplete="new-password" />
            </div>
          ) : (
            <div className="field">
              <label htmlFor="email">Email</label>
              <input id="email" name="email" type="email" required autoComplete="email" />
            </div>
          )}

          {status ? <div className="alert success">{status}</div> : null}
          {error ? <div className="alert error">{error}</div> : null}

          <button className="button" type="submit" disabled={busy || (status !== null && token !== null)}>
            {busy ? "Working…" : token ? "Change password" : "Send reset link"}
          </button>
        </form>

        <p className="small" style={{ marginTop: 18 }}>
          <Link href="/login">Back to sign in</Link>
        </p>
      </div>
    </div>
  );
}

export default function ResetPasswordPage() {
  return (
    <Suspense fallback={<div className="auth-panel">Loading…</div>}>
      <ResetPassword />
    </Suspense>
  );
}
