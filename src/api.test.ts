import { describe, it, expect } from "vitest";
import { sampleTutors } from "./data";
import { api } from "./api";
describe("After5 preview workflow", () => {
  it("connects enrollment, tutor request, acceptance and messages", async () => {
    const challenge = await api.requestOtp(
      "+917111111111",
      "Parent",
      "Sample Parent",
    );
    await api.verifyOtp(challenge.challengeId, "123456");
    const child = await api.addChild({
      name: "Sample Child",
      grade: "3",
      board: "CBSE",
      subject: "Mathematics",
      locality: "Kondapur",
      address: "Fictional address for preview",
    });
    const request = await api.requestLesson({
      tutorId: sampleTutors[0].id,
      childId: child.id,
      slot: new Date(Date.now() + 86400000).toISOString(),
      message: "Help with fractions",
    });
    expect(request.status).toBe("Pending");
    expect((await api.requests()).some((r) => r.id === request.id)).toBe(true);
    const tutor = await api.requestOtp(
      "+918111111111",
      "Tutor",
      "Sample Tutor",
    );
    await api.verifyOtp(tutor.challengeId, "123456");
    expect((await api.requests()).some((r) => r.id === request.id)).toBe(true);
    await api.updateRequest(request.id, "Accepted");
    await api.sendMessage(request.id, "Happy to help. See you tomorrow.");
    expect((await api.messages(request.id)).length).toBe(2);
  });
  it("rejects incorrect preview codes", async () => {
    const challenge = await api.requestOtp("+917111111112", "Parent", "Sample");
    await expect(
      api.verifyOtp(challenge.challengeId, "000000"),
    ).rejects.toThrow();
  });
  it("disables real document uploads in demo", async () => {
    await expect(
      api.uploadDocument(
        { name: "identity.pdf" } as File,
        "GovernmentId",
        "fictional",
      ),
    ).rejects.toThrow("live API");
  });
});
