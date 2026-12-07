"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { api, clearSession, useSession } from "@/lib/api";

const NAV = [
  { href: "/", label: "Dashboards" },
  { href: "/imports", label: "Imports" },
  { href: "/team", label: "Team" },
];

export function AppShell({
  children,
  title,
  subtitle,
  actions,
}: {
  children: React.ReactNode;
  title: string;
  subtitle?: string;
  actions?: React.ReactNode;
}) {
  const session = useSession();
  const pathname = usePathname();
  const router = useRouter();
  const [navOpen, setNavOpen] = useState(false);

  useEffect(() => {
    if (session === null) {
      router.replace("/login");
    }
  }, [session, router]);

  useEffect(() => {
    setNavOpen(false);
  }, [pathname]);

  if (!session) {
    return <div className="main">Loading…</div>;
  }

  async function signOut() {
    try {
      await api("/auth/logout", {
        method: "POST",
        body: { refreshToken: session!.refreshToken },
        auth: false,
      });
    } catch {
      // The local session is cleared regardless of the server response.
    }

    clearSession();
    router.replace("/login");
  }

  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand-row">
          <Link href="/" className="brand">
            <span className="brand-mark">E</span>
            ExChart
          </Link>
          <button
            type="button"
            className="nav-toggle"
            aria-label="Toggle navigation"
            aria-expanded={navOpen}
            onClick={() => setNavOpen((open) => !open)}
          >
            {navOpen ? "×" : "☰"}
          </button>
        </div>

        <nav className={`nav ${navOpen ? "open" : ""}`}>
          {NAV.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              className={pathname === item.href || (item.href !== "/" && pathname.startsWith(item.href)) ? "active" : ""}
            >
              {item.label}
            </Link>
          ))}
        </nav>

        <div className="sidebar-footer">
          <div>
            <strong>{session.organization.name}</strong>
            {session.role}
          </div>
          <button className="button ghost small" onClick={signOut} style={{ color: "#c9cde6" }}>
            Sign out
          </button>
        </div>
      </aside>

      <main className="main">
        <header className="page-header">
          <div>
            <h1>{title}</h1>
            {subtitle ? <p>{subtitle}</p> : null}
          </div>
          {actions ? <div className="row">{actions}</div> : null}
        </header>
        {children}
      </main>
    </div>
  );
}