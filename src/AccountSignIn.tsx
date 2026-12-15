import { useEffect, useRef, useState, type FormEvent } from "react";
import { api, http } from "./api";
import type { Role, User } from "./types";

export function AccountSignIn({ role, onSuccess }: { role: Role; onSuccess: (user: User) => void }) {
  const [enabled, setEnabled] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const form = useRef<HTMLFormElement>(null);
  const current = useRef({ role, onSuccess });
  current.current = { role, onSuccess };
  useEffect(() => {
    let cancelled = false;
    http<{ reviewerSignInEnabled?: boolean }>("/api/config").then(c => { if (!cancelled) setEnabled(c.reviewerSignInEnabled === true); }).catch(() => {});
    return () => { cancelled = true; };
  }, []);
  useEffect(() => { setError(""); form.current?.reset(); }, [role]);
  if (!enabled || role === "Admin") return null;
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const data = new FormData(event.currentTarget);
    const selected = role;
    setBusy(true); setError("");
    try {
      const user = await api.reviewLogin(String(data.get("username")), String(data.get("password")), selected);
      form.current?.reset();
      current.current.onSuccess(user);
    } catch (e) { setError(e instanceof Error ? e.message : "Sign-in failed."); }
    finally { setBusy(false); }
  }
  return <details className="account-sign-in"><summary>Sign in with an After5 account</summary>
    <form ref={form} onSubmit={submit}>
      <label className="field"><span>Username</span><input name="username" autoComplete="username" required maxLength={100} disabled={busy} /></label>
      <label className="field"><span>Password</span><input name="password" type="password" autoComplete="current-password" required maxLength={200} disabled={busy} /></label>
      {error && <p role="alert" className="notice">{error}</p>}
      <button type="submit" className="button primary" disabled={busy}>{busy ? "Signing in…" : "Sign in"}</button>
    </form>
  </details>;
}
