import { createHash } from "node:crypto";
import { beforeEach, describe, expect, it, vi } from "vitest";
const native = vi.hoisted(() => ({ platform: "android", signIn: vi.fn(), signOut: vi.fn() }));
vi.mock("@capacitor/core", () => ({ Capacitor: { getPlatform: () => native.platform }, registerPlugin: () => native }));
vi.mock("./api", () => ({ http: vi.fn(), api: { nativeGoogleLogin: vi.fn() } }));
import { api, http } from "./api";
import { nativeGoogleLogin, clearNativeGoogleSession } from "./nativeGoogle";

beforeEach(() => {
  vi.clearAllMocks(); native.platform = "android";
  vi.mocked(http).mockImplementation(async path => path === "/api/config"
    ? { googleClientId: "public-client.apps.googleusercontent.com" }
    : { challengeId: "challenge-1", nonce: "server-nonce" });
  native.signIn.mockResolvedValue({ idToken: "fictional-test-token" });
  native.signOut.mockResolvedValue(undefined);
  vi.mocked(api.nativeGoogleLogin).mockResolvedValue({ id: "one", name: "Learner", role: "Parent", phone: "" });
});

describe("native identity exchange", () => {
  it("binds the device's verifier to the challenge and sends the token only to the native endpoint", async () => {
    await nativeGoogleLogin("Parent");
    const proof = JSON.parse(vi.mocked(http).mock.calls[1][1]!.body as string);
    const exchange = vi.mocked(api.nativeGoogleLogin).mock.calls[0];
    expect(exchange.slice(0,3)).toEqual(["fictional-test-token", "Parent", "challenge-1"]);
    expect(exchange[3]).toMatch(/^[A-Za-z0-9_-]{43}$/);
    expect(proof).toEqual({ codeChallenge: createHash("sha256").update(exchange[3]).digest("hex").toUpperCase() });
    expect(native.signIn).toHaveBeenCalledWith({ clientId: "public-client.apps.googleusercontent.com", nonce: "server-nonce" });
  });
  it("does not exchange credentials after cancellation or when configuration is missing", async () => {
    native.signIn.mockRejectedValueOnce(new Error("Cancelled"));
    await expect(nativeGoogleLogin("Tutor")).rejects.toThrow("Cancelled");
    expect(api.nativeGoogleLogin).not.toHaveBeenCalled();
    vi.mocked(http).mockResolvedValueOnce({});
    await expect(nativeGoogleLogin("Tutor")).rejects.toThrow("awaiting configuration");
    expect(native.signIn).toHaveBeenCalledTimes(1);
  });
  it("clears Android credential state on sign-out without blocking local sign-out", async () => {
    native.signOut.mockRejectedValueOnce(new Error("Offline"));
    await expect(clearNativeGoogleSession()).resolves.toBeUndefined();
    expect(native.signOut).toHaveBeenCalledTimes(1);
    native.platform = "web";
    await clearNativeGoogleSession();
    expect(native.signOut).toHaveBeenCalledTimes(1);
  });
});
