import { beforeEach, describe, expect, it, vi } from "vitest";
import requestConfig from "@/i18n/request";

const cookieValue = vi.hoisted(() => ({ value: undefined as string | undefined }));

vi.mock("next-intl/server", () => ({
  getRequestConfig: <T>(config: T) => config,
}));

vi.mock("next/headers", () => ({
  cookies: async () => ({ get: () => (cookieValue.value ? { value: cookieValue.value } : undefined) }),
}));

describe("requestConfig", () => {
  beforeEach(() => { cookieValue.value = undefined; });

  it("uses the request locale when valid", async () => {
    const config = await requestConfig({ requestLocale: Promise.resolve("en") });
    expect(config.locale).toBe("en");
  });

  it("falls back to the NEXT_LOCALE cookie when the request has no locale", async () => {
    cookieValue.value = "en";
    const config = await requestConfig({ requestLocale: Promise.resolve(undefined) });
    expect(config.locale).toBe("en");
  });

  it("falls back to Spanish for an unsupported locale", async () => {
    const config = await requestConfig({ requestLocale: Promise.resolve("fr") });
    expect(config.locale).toBe("es");
  });

  it("falls back to Spanish when locale is undefined", async () => {
    const config = await requestConfig({ requestLocale: Promise.resolve(undefined) });
    expect(config.locale).toBe("es");
  });
});
