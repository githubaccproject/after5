// @vitest-environment jsdom
import { act, StrictMode } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { GoogleSignIn } from "./GoogleSignIn";
import { api, http } from "./api";
import type { Role, User } from "./types";

vi.mock("./api", () => ({ api: { googleLogin: vi.fn() }, http: vi.fn() }));
vi.mock("@capacitor/core", () => ({ Capacitor: { isNativePlatform: () => false } }));

let root: Root;
let container: HTMLDivElement;
let credentialCallback: (response: { credential: string }) => void;
const initialize = vi.fn();
const renderButton = vi.fn();
const onSuccess = vi.fn();
const user: User = { id: "learner-1", name: "Learner", role: "Parent", phone: "" };

function render(role: Role, success = onSuccess) {
  return act(async () => {
    root.render(<StrictMode><GoogleSignIn role={role} onSuccess={success} /></StrictMode>);
  });
}

beforeEach(() => {
  vi.clearAllMocks();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  container = document.createElement("div");
  document.body.append(container);
  root = createRoot(container);
  initialize.mockImplementation(options => { credentialCallback = options.callback; });
  renderButton.mockImplementation(element => {
    const iframe = document.createElement("iframe");
    iframe.title = "Sign in with Google";
    element.replaceChildren(iframe);
  });
  window.google = { accounts: { id: { initialize, renderButton } } };
  vi.mocked(http).mockImplementation(async path => {
    if (path === "/api/config") return { googleClientId: "test.apps.googleusercontent.com" };
    if (path === "/api/auth/google/challenge") return { nonce: "test-nonce" };
    throw new Error("Unexpected request");
  });
  vi.mocked(api.googleLogin).mockResolvedValue(user);
});

afterEach(async () => {
  await act(async () => root.unmount());
  container.remove();
  delete window.google;
});

describe("Google sign-in role switching", () => {
  it("keeps the same Google button and nonce when switching tabs in Strict Mode", async () => {
    await render("Parent");
    const iframe = container.querySelector("iframe");
    expect(iframe).not.toBeNull();
    await render("Tutor");
    await render("Parent");
    await render("Tutor");
    expect(container.querySelector("iframe")).toBe(iframe);
    expect(initialize).toHaveBeenCalledTimes(1);
    expect(renderButton).toHaveBeenCalledTimes(1);
    expect(http).toHaveBeenCalledTimes(2);
    expect(initialize.mock.calls[0][0].nonce).toBe("test-nonce");
    await act(async () => credentialCallback({ credential: "google-token" }));
    expect(api.googleLogin).toHaveBeenCalledWith("google-token", "Tutor");
    expect(onSuccess).toHaveBeenCalledWith(user);
  });

  it("uses the latest role even when tabs change while the challenge is loading", async () => {
    let finishChallenge!: (value: { nonce: string }) => void;
    vi.mocked(http).mockImplementation(async path => path === "/api/config"
      ? { googleClientId: "test.apps.googleusercontent.com" }
      : new Promise<{ nonce: string }>(resolve => { finishChallenge = resolve; }));
    await render("Parent");
    await render("Tutor");
    expect(initialize).not.toHaveBeenCalled();
    await act(async () => finishChallenge({ nonce: "delayed-nonce" }));
    expect(initialize).toHaveBeenCalledTimes(1);
    expect(http).toHaveBeenCalledTimes(2);
    await act(async () => credentialCallback({ credential: "google-token" }));
    expect(api.googleLogin).toHaveBeenCalledWith("google-token", "Tutor");
  });

  it("does not initialise or sign in after the dialog is closed", async () => {
    await render("Parent");
    await act(async () => root.render(null));
    await act(async () => credentialCallback({ credential: "late-token" }));
    expect(api.googleLogin).not.toHaveBeenCalled();
    expect(onSuccess).not.toHaveBeenCalled();
  });

  it("shows failures without rebuilding the button and uses the latest success callback", async () => {
    await render("Parent");
    const iframe = container.querySelector("iframe");
    vi.mocked(api.googleLogin).mockRejectedValueOnce(new Error("Choose the role associated with your account."));
    await act(async () => credentialCallback({ credential: "first-token" }));
    expect(container.querySelector('[role="status"]')?.textContent).toContain("Choose the role");
    const latestSuccess = vi.fn();
    await render("Tutor", latestSuccess);
    await act(async () => credentialCallback({ credential: "retry-token" }));
    expect(api.googleLogin).toHaveBeenLastCalledWith("retry-token", "Tutor");
    expect(latestSuccess).toHaveBeenCalledWith(user);
    expect(onSuccess).not.toHaveBeenCalled();
    expect(container.querySelector("iframe")).toBe(iframe);
    expect(initialize).toHaveBeenCalledTimes(1);
  });
});
