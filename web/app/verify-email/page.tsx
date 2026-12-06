"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { api, errorMessage } from "@/lib/api";

function VerifyEmail() {
  const params = useSearchParams();
  const token = params.get("token");
  const [state, setState] = useState<"working" | "done" | "failed">("working");
  const [message, setMessage] = useState<string>("");

  useEffect(() => {
    if (!token) {
      setState("failed");
      setMessage("The link does not contain a verification token.");
      return;
    }

    api("/auth/verify-email/confirm", { method: "POST", body: { token }, auth: false })
      .then(() => setState("done"))
      .catch((error) => {
        setState("failed");
        setMessage(errorMessage(error));
      });
  }, [token]);

  return (
    <div className="auth-panel" style={{ minHeight: "100vh" }}>
      <div className="auth-card card stack">
        <h2>Email confirmation</h2>
        {state === "working" ? <p className="muted">Confirming your address…</p> : null}
        {state === "done" ? (
          <div className="alert success">Your email address is confirmed.</div>
        ) : null}
        {state === "failed" ? <div className="alert error">{message}</div> : null}
        <Link className="button" href="/">
          Go to your workspace
        </Link>
      </div>
    </div>
  );
}

export default function VerifyEmailPage() {
  return (
    <Suspense fallback={<div className="auth-panel">Loading…</div>}>
      <VerifyEmail />
    </Suspense>
  );
}
