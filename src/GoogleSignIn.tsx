import { useEffect, useRef, useState } from "react";
import { Capacitor } from "@capacitor/core";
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
  if (native) return <p className="notice">For this Android preview, use Google sign-in on after5tutors.in in Chrome. Native Android Google sign-in is not available yet.</p>;
  return <div className="google-sign-in" aria-busy={busy}>
    <div className="google-button-slot" ref={button} style={busy ? { pointerEvents: "none", opacity: 0.6 } : undefined} />
    <p role="status">{message}</p>
    <p className="form-foot">{role === "Admin" ? "Use your authorised administrator Google account." : "Sign in for yourself or arrange tuition for someone else."} Your Google password is never shared with After5.</p>
  </div>;
}
