import { useEffect, useRef, useState } from "react";
import { Capacitor } from "@capacitor/core";
import { nativeGoogleLogin } from "./nativeGoogle";
import { api, http } from "./api";
import type { Role, User } from "./types";

type GoogleApi = { accounts: { id: {
  initialize: (options: { client_id: string; nonce: string; auto_select: boolean; callback: (response: { credential: string }) => void }) => void;
  renderButton: (element: HTMLElement, options: { theme: string; size: string; text: string; width: number }) => void;
} } };
declare global { interface Window { google?: GoogleApi } }
let loading: Promise<void> | undefined;
function loadGoogle() {
  return loading ??= new Promise<void>((resolve, reject) => {
    if (window.google) { resolve(); return; }
    const script = document.createElement("script");
    script.src = "https://accounts.google.com/gsi/client";
    script.async = true;
    script.onload = () => resolve();
    script.onerror = () => { script.remove(); loading = undefined; reject(new Error("Google sign-in could not load. Check your connection and reopen sign-in.")); };
    document.head.appendChild(script);
  });
}

export function GoogleSignIn({ role, onSuccess }: { role: Role; onSuccess: (user: User) => void }) {
  const button = useRef<HTMLDivElement>(null);
  const success = useRef(onSuccess);
  success.current = onSuccess;
  const selectedRole = useRef(role);
  selectedRole.current = role;
  // Share setup across Strict Mode's effect replay without requesting two nonce cookies.
  const setup = useRef<Promise<{ clientId: string; nonce: string }> | null>(null);
  const [message, setMessage] = useState("Loading Google sign-in…");
  const [busy, setBusy] = useState(false);
  const native = Capacitor.isNativePlatform();
  useEffect(() => {
    if (native) return;
    let cancelled = false;
    setMessage("Loading Google sign-in…");
    (async () => {
      setup.current ??= (async () => {
        const config = await http<{ googleClientId?: string }>("/api/config");
        if (!config.googleClientId) throw new Error("Google sign-in will be available once setup is complete.");
        const { nonce } = await http<{ nonce: string }>("/api/auth/google/challenge");
        await loadGoogle();
        return { clientId: config.googleClientId, nonce };
      })();
      const { clientId, nonce } = await setup.current;
      if (cancelled || !button.current) return;
      window.google!.accounts.id.initialize({ client_id: clientId, nonce, auto_select: false,
        callback: async ({ credential }) => {
          if (cancelled) return;
          setBusy(true);
          setMessage("Signing you in…");
          try { const user = await api.googleLogin(credential, selectedRole.current); if (!cancelled) success.current(user); }
          catch (error) { if (!cancelled) setMessage(error instanceof Error ? error.message : "Sign-in failed. Please reopen sign-in."); }
          finally { if (!cancelled) setBusy(false); }
        } });
      window.google!.accounts.id.renderButton(button.current, { theme: "outline", size: "large", text: "continue_with", width: 300 });
      setMessage("");
    })().catch(error => { if (!cancelled) setMessage(error instanceof Error ? error.message : "Google sign-in is unavailable."); });
    return () => { cancelled = true; };
  }, [native]);
  async function nativeSignIn() {
    if (busy) return;
    const chosen = selectedRole.current;
    setBusy(true); setMessage("Opening Google sign-in…");
    try { const user = await nativeGoogleLogin(chosen); success.current(user); }
    catch (error) { setMessage(error instanceof Error ? error.message : "Google sign-in could not complete. Please try again."); }
    finally { setBusy(false); }
  }
  if (native) return <div className="google-sign-in" aria-busy={busy}>
    <div className="google-button-slot"><button type="button" className="native-google-button" onClick={nativeSignIn} disabled={busy}>
      <svg aria-hidden="true" width="20" height="20" viewBox="0 0 48 48"><path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"/><path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6C44.4 38.04 46.98 31.9 46.98 24.55z"/><path fill="#FBBC05" d="M10.53 28.59A14.4 14.4 0 0 1 9.75 24c0-1.59.27-3.13.76-4.59l-7.98-6.19A23.9 23.9 0 0 0 0 24c0 3.87.93 7.53 2.56 10.78z"/><path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.91-5.8l-7.73-6c-2.15 1.45-4.92 2.3-8.18 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"/></svg>
      Continue with Google</button></div>
    <p role="status">{busy ? message : message === "Loading Google sign-in…" ? "" : message}</p>
    <p className="form-foot">Choose your Google account to continue. Your Google password is never shared with After5.</p>
  </div>;
  return <div className="google-sign-in" aria-busy={busy}>
    <div className="google-button-slot" ref={button} style={busy ? { pointerEvents: "none", opacity: 0.6 } : undefined} />
    <p role="status">{message}</p>
    <p className="form-foot">{role === "Admin" ? "Use your authorised administrator Google account." : "Sign in for yourself or arrange tuition for someone else."} Your Google password is never shared with After5.</p>
  </div>;
}
