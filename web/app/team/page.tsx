"use client";

import { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { api, errorMessage, useSession } from "@/lib/api";
import { formatDate } from "@/lib/format";
import type { Invitation, Member } from "@/lib/types";
import { ROLES } from "@/lib/types";

const ADMIN_ROLES = ["Owner", "Administrator"];

export default function TeamPage() {
  const session = useSession();
  const [members, setMembers] = useState<Member[] | null>(null);
  const [invitations, setInvitations] = useState<Invitation[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const organizationId = session?.organization.id;
  const isAdmin = session ? ADMIN_ROLES.includes(session.role) : false;

  const load = useCallback(async () => {
    if (!organizationId) {
      return;
    }

    const [memberList, invitationList] = await Promise.all([
      api<Member[]>(`/organizations/${organizationId}/members`),
      api<Invitation[]>(`/organizations/${organizationId}/invitations`),
    ]);
    setMembers(memberList);
    setInvitations(invitationList);
  }, [organizationId]);

  useEffect(() => {
    if (!session) {
      return;
    }

    load().catch((caught) => setError(errorMessage(caught)));
  }, [session, load]);

  async function act(action: () => Promise<void>, message?: string) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await action();
      await load();
      if (message) {
        setNotice(message);
      }
    } catch (caught) {
      setError(errorMessage(caught));
    } finally {
      setBusy(false);
    }
  }

  async function addMember(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const formElement = event.currentTarget;

    await act(async () => {
      await api(`/organizations/${organizationId}/members`, {
        method: "POST",
        body: { email: form.get("email"), role: form.get("role") },
      });
      formElement.reset();
    }, "Member added.");
  }

  async function invite(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const formElement = event.currentTarget;

    await act(async () => {
      const created = await api<Invitation>(`/organizations/${organizationId}/invitations`, {
        method: "POST",
        body: { email: form.get("email"), role: form.get("role"), validityDays: 7 },
      });
      formElement.reset();
      setNotice(
        `Invitation created. Send this single-use token to the invitee: ${created.token ?? "(not returned)"}`,
      );
    });
  }

  return (
    <AppShell
      title="Team"
      subtitle="Membership is enforced on every request: the organisation comes from the validated token, never from the client."
    >
      {error ? <div className="alert error" style={{ marginBottom: 14 }}>{error}</div> : null}
      {notice ? <div className="alert success" style={{ marginBottom: 14 }}>{notice}</div> : null}

      {!isAdmin ? (
        <div className="alert info">
          Only owners and administrators can manage members. You are signed in as {session?.role}.
        </div>
      ) : null}

      <div className="grid cols-2">
        <div className="card">
          <h2>Members</h2>
          {members === null ? <p className="muted small">Loading…</p> : null}
          {members ? (
            <div className="table-wrap" style={{ marginTop: 12 }}>
              <table>
                <thead>
                  <tr>
                    <th>Person</th>
                    <th>Role</th>
                    <th>Joined</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {members.map((member) => (
                    <tr key={member.userId}>
                      <td>
                        <strong>{member.displayName}</strong>
                        <div className="small muted">{member.email}</div>
                      </td>
                      <td>
                        {isAdmin ? (
                          <select
                            value={member.role}
                            disabled={busy}
                            onChange={(event) =>
                              act(async () => {
                                await api(`/organizations/${organizationId}/members/${member.userId}`, {
                                  method: "PATCH",
                                  body: { role: event.target.value },
                                });
                              }, "Role updated.")
                            }
                          >
                            {ROLES.map((role) => (
                              <option key={role} value={role}>
                                {role}
                              </option>
                            ))}
                          </select>
                        ) : (
                          <span className="badge neutral">{member.role}</span>
                        )}
                      </td>
                      <td className="small muted">{formatDate(member.joinedAt)}</td>
                      <td style={{ textAlign: "right" }}>
                        {isAdmin ? (
                          <button
                            className="button danger small"
                            disabled={busy}
                            onClick={() =>
                              act(async () => {
                                await api(`/organizations/${organizationId}/members/${member.userId}`, {
                                  method: "DELETE",
                                });
                              }, "Member removed.")
                            }
                          >
                            Remove
                          </button>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </div>

        <div className="stack">
          {isAdmin ? (
            <>
              <form className="card stack" onSubmit={addMember}>
                <h2>Add an existing account</h2>
                <p className="small muted">The account must already exist. Otherwise send an invitation.</p>
                <div className="field">
                  <label htmlFor="member-email">Email</label>
                  <input id="member-email" name="email" type="email" required />
                </div>
                <div className="field">
                  <label htmlFor="member-role">Role</label>
                  <select id="member-role" name="role" defaultValue="Analyst">
                    {ROLES.map((role) => (
                      <option key={role} value={role}>
                        {role}
                      </option>
                    ))}
                  </select>
                </div>
                <button className="button" type="submit" disabled={busy}>
                  Add member
                </button>
              </form>

              <form className="card stack" onSubmit={invite}>
                <h2>Invite by email</h2>
                <p className="small muted">
                  Invitations are hashed, single-use and expire after seven days. The token is shown
                  once; deliver it through your own channel.
                </p>
                <div className="field">
                  <label htmlFor="invite-email">Email</label>
                  <input id="invite-email" name="email" type="email" required />
                </div>
                <div className="field">
                  <label htmlFor="invite-role">Role</label>
                  <select id="invite-role" name="role" defaultValue="Analyst">
                    {ROLES.map((role) => (
                      <option key={role} value={role}>
                        {role}
                      </option>
                    ))}
                  </select>
                </div>
                <button className="button" type="submit" disabled={busy}>
                  Create invitation
                </button>
              </form>
            </>
          ) : null}

          <div className="card">
            <h2>Invitations</h2>
            {invitations.length === 0 ? <p className="muted small">No invitations yet.</p> : null}
            <div className="stack" style={{ marginTop: 10 }}>
              {invitations.map((invitation) => (
                <div className="revision" key={invitation.id}>
                  <span>
                    <strong>{invitation.email}</strong>
                    <div className="small muted">
                      {invitation.role} · expires {formatDate(invitation.expiresAt)}
                    </div>
                  </span>
                  <span className="row">
                    <span className={`badge ${invitation.isPending ? "draft" : "neutral"}`}>
                      {invitation.isPending ? "Pending" : "Closed"}
                    </span>
                    {isAdmin && invitation.isPending ? (
                      <button
                        className="button danger small"
                        disabled={busy}
                        onClick={() =>
                          act(async () => {
                            await api(`/organizations/${organizationId}/invitations/${invitation.id}`, {
                              method: "DELETE",
                            });
                          }, "Invitation revoked.")
                        }
                      >
                        Revoke
                      </button>
                    ) : null}
                  </span>
                </div>
              ))}
            </div>
          </div>
        </div>
      </div>
    </AppShell>
  );
}
