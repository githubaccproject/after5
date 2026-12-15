import { Capacitor, registerPlugin } from "@capacitor/core";
import { api, http } from "./api";
import type { Role } from "./types";

const Google = registerPlugin<{
  signIn(options: { clientId: string; nonce: string }): Promise<{ idToken: string }>;
  signOut(): Promise<void>;
}>("After5Google");

export async function nativeGoogleLogin(role: Role) {
  if (Capacitor.getPlatform() !== "android") throw new Error("Google sign-in is currently supported on Android and the website.");
  const { googleClientId } = await http<{ googleClientId?: string }>("/api/config");
  if (!googleClientId) throw new Error("Google sign-in is awaiting configuration.");
  // The verifier remains on this device. The API stores only its SHA-256 hash.
  const verifier = btoa(String.fromCharCode(...crypto.getRandomValues(new Uint8Array(32))))
    .replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(verifier)));
  const codeChallenge = Array.from(digest, x => x.toString(16).padStart(2, "0")).join("").toUpperCase();
  const { challengeId, nonce } = await http<{ challengeId: string; nonce: string }>("/api/auth/google/native/challenge", {
    method: "POST", body: JSON.stringify({ codeChallenge }),
  });
  const { idToken } = await Google.signIn({ clientId: googleClientId, nonce });
  return api.nativeGoogleLogin(idToken, role, challengeId, verifier);
}

export async function clearNativeGoogleSession() {
  if (Capacitor.getPlatform() === "android") await Google.signOut().catch(() => {});
}
