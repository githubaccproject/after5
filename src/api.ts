import type {
  Child,
  DocumentRecord,
  LessonRequest,
  Message,
  Role,
  Tutor,
  TutorApplication,
  User,
} from "./types";
import { sampleTutors } from "./data";
const configuredApiBase = import.meta.env.VITE_API_BASE_URL?.replace(/\/$/, "");
export const API_BASE = configuredApiBase === "same-origin" ? window.location.origin : configuredApiBase;
export const isDemo = !API_BASE;
let accessToken: string | undefined;
let session: User | null = null;
const children: Child[] = [];
const requests: LessonRequest[] = [];
const messages: Message[] = [];
const applications: TutorApplication[] = [];
export const setToken = (token?: string) => {
  accessToken = token;
};
export async function http<T>(
  path: string,
  init: RequestInit = {},
): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers: {
      ...(init.body instanceof FormData
        ? {}
        : { "Content-Type": "application/json" }),
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...init.headers,
    },
  });
  if (!response.ok) {
    if (response.status === 401 && accessToken) { setToken(); window.dispatchEvent(new Event("after5-session-expired")); }
    const data = await response.json().catch(() => ({}));
    throw new Error(
      data.detail || data.title || "Something went wrong. Please try again.",
    );
  }
  return response.status === 204 ? (undefined as T) : response.json();
}
export const api = {
  async nativeGoogleLogin(credential: string, role: Role, challengeId: string, codeVerifier: string) {
    const result = await http<{ user: User; accessToken: string }>(role === "Admin" ? "/api/auth/google/native/admin" : "/api/auth/google/native", {
      method: "POST", body: JSON.stringify({ credential, role, challengeId, codeVerifier }),
    });
    setToken(result.accessToken);
    return result.user;
  },
  async reviewLogin(username: string, password: string, role: Role) {
    const result = await http<{ user: User; accessToken: string }>("/api/auth/review", {
      method: "POST", body: JSON.stringify({ username, password, role }),
    });
    setToken(result.accessToken);
    return result.user;
  },
  async googleLogin(credential: string, role: Role) {
    const result = await http<{user: User; accessToken: string}>(role === "Admin" ? "/api/auth/google/admin" : "/api/auth/google", { method: "POST", body: JSON.stringify({credential, role}) });
    setToken(result.accessToken);
    return result.user;
  },
  async requestOtp(phone: string, role: Role, name: string) {
    if (!isDemo)
      return http<{ challengeId: string; developmentCode?: string }>(
        "/api/auth/otp/request",
        { method: "POST", body: JSON.stringify({ phone, role, name }) },
      );
    return {
      challengeId: JSON.stringify({ phone, role, name }),
      developmentCode: "123456",
    };
  },
  async verifyOtp(challengeId: string, code: string) {
    if (!isDemo) {
      const result = await http<{ user: User; accessToken: string }>(
        "/api/auth/otp/verify",
        { method: "POST", body: JSON.stringify({ challengeId, code }) },
      );
      setToken(result.accessToken);
      return result.user;
    }
    if (code !== "123456") throw new Error("Enter the preview code 123456.");
    const { phone, role, name } = JSON.parse(challengeId);
    session = {
      id:
        role === "Parent"
          ? "demo-parent"
          : role === "Tutor"
            ? "u-t1"
            : "demo-admin",
      name: name || "Guest",
      role,
      phone,
    };
    return session;
  },
  async tutors() {
    return isDemo ? [...sampleTutors] : http<Tutor[]>("/api/tutors");
  },
  async children() {
    return isDemo ? [...children] : http<Child[]>("/api/children");
  },
  async addChild(value: Omit<Child, "id">) {
    if (!isDemo)
      return http<Child>("/api/children", {
        method: "POST",
        body: JSON.stringify(value),
      });
    const child = { ...value, id: crypto.randomUUID() };
    children.push(child);
    return child;
  },
  async requests() {
    return isDemo
      ? requests.filter(
          (r) =>
            session?.role === "Admin" ||
            (session?.role === "Tutor"
              ? r.tutorId === "t1"
              : r.parentId === session?.id),
        )
      : http<LessonRequest[]>("/api/requests");
  },
  async requestLesson(value: {
    tutorId: string;
    childId: string;
    slot: string;
    message: string;
  }) {
    if (!isDemo)
      return http<LessonRequest>("/api/requests", {
        method: "POST",
        body: JSON.stringify(value),
      });
    const child = children.find((c) => c.id === value.childId);
    const tutor = sampleTutors.find((t) => t.id === value.tutorId);
    if (!child || !tutor) throw new Error("Please select a child and tutor.");
    const request: LessonRequest = {
      ...value,
      id: crypto.randomUUID(),
      parentId: session!.id,
      childName: child.name,
      tutorName: tutor.name,
      status: "Pending",
      createdAt: new Date().toISOString(),
    };
    requests.unshift(request);
    if (value.message)
      messages.push({
        id: crypto.randomUUID(),
        requestId: request.id,
        senderId: session!.id,
        senderName: session!.name,
        body: value.message,
        createdAt: request.createdAt,
      });
    return request;
  },
  async updateRequest(id: string, status: LessonRequest["status"]) {
    if (!isDemo)
      return http<LessonRequest>(`/api/requests/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify({ status }),
      });
    const request = requests.find((r) => r.id === id);
    if (!request) throw new Error("Request not found");
    request.status = status;
    return { ...request };
  },
  async messages(requestId: string) {
    return isDemo
      ? messages.filter((m) => m.requestId === requestId)
      : http<Message[]>(`/api/requests/${requestId}/messages`);
  },
  async requestAddress(requestId: string) {
    if (!isDemo)
      return http<{ address: string; locality: string; city: string }>(
        `/api/requests/${requestId}/address`,
      );
    const request = requests.find((r) => r.id === requestId);
    if (!request || request.status !== "Accepted" || session?.role !== "Tutor")
      throw new Error(
        "The address is available to your tutor after acceptance.",
      );
    const child = children.find((c) => c.id === request.childId)!;
    return {
      address: child.address,
      locality: child.locality,
      city: "Hyderabad",
    };
  },
  async sendMessage(requestId: string, body: string) {
    if (!isDemo)
      return http<Message>(`/api/requests/${requestId}/messages`, {
        method: "POST",
        body: JSON.stringify({ body }),
      });
    const message = {
      id: crypto.randomUUID(),
      requestId,
      senderId: session!.id,
      senderName: session!.name,
      body,
      createdAt: new Date().toISOString(),
    };
    messages.push(message);
    return message;
  },
  async application() {
    return isDemo
      ? applications.find((a) => a.id === session?.id) || null
      : http<TutorApplication | null>("/api/tutor/application");
  },
  async submitApplication(
    value: Omit<TutorApplication, "id" | "status" | "documents">,
  ) {
    if (!isDemo)
      return http<TutorApplication>("/api/tutor/application", {
        method: "PUT",
        body: JSON.stringify(value),
      });
    const app = {
      ...value,
      id: session!.id,
      status: "Pending",
      documents:
        applications.find((a) => a.id === session!.id)?.documents || [],
    };
    const index = applications.findIndex((a) => a.id === session!.id);
    if (index >= 0) applications[index] = app;
    else applications.push(app);
    return app;
  },
  async uploadDocument(file: File, kind: string, idNumber: string) {
    if (isDemo)
      throw new Error(
        "Document uploads are available only when connected to the live API. Please do not upload personal documents into this preview.",
      );
    const form = new FormData();
    form.append("file", file);
    form.append("kind", kind);
    form.append("idNumber", idNumber);
    return http<DocumentRecord>("/api/tutor/documents", {
      method: "POST",
      body: form,
    });
  },
  async applications() {
    return isDemo
      ? [...applications]
      : http<TutorApplication[]>("/api/admin/applications");
  },
  async reviewApplication(id: string, status: string, reason?: string) {
    if (!isDemo)
      return http(`/api/admin/applications/${id}/review`, {
        method: "POST",
        body: JSON.stringify({ status, reason }),
      });
    const app = applications.find((a) => a.id === id);
    if (app) app.status = status;
  },
  async documentUrl(id: string) {
    return http<{ url: string }>(`/api/admin/documents/${id}/url`);
  },
};
