import { describe, expect, it, vi } from "vitest";

const { apiFetch } = vi.hoisted(() => ({ apiFetch: vi.fn() }));

vi.mock("@/lib/api/client", () => ({ apiFetch }));

import { POST } from "./route";

const context = (path: string[]) => ({ params: Promise.resolve({ path }) });

describe("public quotes BFF route", () => {
  it("forwards JSON bodies as text", async () => {
    apiFetch.mockResolvedValue(new Response("{}", { status: 201 }));
    const request = new Request("http://localhost/api/public/quotes/tok/receipt", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ amount: 100 }),
    });

    const response = await POST(request, context(["tok", "receipt"]));

    expect(response.status).toBe(201);
    const [target, accessToken, init] = apiFetch.mock.calls[0] as [string, unknown, RequestInit];
    expect(target).toBe("public/quotes/tok/receipt");
    expect(accessToken).toBeUndefined();
    expect(new Headers(init.headers).get("content-type")).toBe("application/json");
    expect(init.body).toBe('{"amount":100}');
  });

  it("forwards multipart receipt uploads untouched", async () => {
    apiFetch.mockResolvedValue(new Response("{}", { status: 201 }));
    const form = new FormData();
    form.append("amount", "100");
    form.append("milestoneId", "milestone-id");
    form.append("file", new Blob(["pdf"], { type: "application/pdf" }), "receipt.pdf");
    const request = new Request("http://localhost/api/public/quotes/tok/receipt/file", { method: "POST", body: form });

    const response = await POST(request, context(["tok", "receipt", "file"]));

    expect(response.status).toBe(201);
    const [target, , init] = apiFetch.mock.calls.at(-1) as [string, unknown, RequestInit];
    expect(target).toBe("public/quotes/tok/receipt/file");
    expect(new Headers(init.headers).get("content-type")).toContain("multipart/form-data");
    expect(init.body).toBeInstanceOf(ArrayBuffer);
  });

  it("rejects invalid paths", async () => {
    const response = await POST(new Request("http://localhost/api/public/quotes/tok/../admin", { method: "POST" }), context(["tok", "..", "admin"]));

    expect(response.status).toBe(400);
    expect(apiFetch).not.toHaveBeenCalledWith("public/quotes/tok/../admin", undefined, expect.anything());
  });
});
