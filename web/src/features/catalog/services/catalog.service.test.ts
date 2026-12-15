import { beforeEach, describe, expect, it, vi } from "vitest";

const { fetchBff } = vi.hoisted(() => ({ fetchBff: vi.fn() }));
vi.mock("@/lib/api/browser-client", () => ({ fetchBff }));

import { catalogService } from "@/features/catalog/services/catalog.service";

const item = {
  id: "113218ad-f5de-47fc-86c8-3b73bf193bb4",
  kind: "extra" as const,
  key: "seo",
  name: "SEO inicial",
  price: 1200,
  isActive: true,
  sortOrder: 10,
};

const input = { kind: item.kind, key: item.key, name: item.name, price: item.price, isActive: item.isActive, sortOrder: item.sortOrder };

describe("catalogService", () => {
  beforeEach(() => fetchBff.mockReset());

  it("lists the catalog through the BFF", async () => {
    fetchBff.mockResolvedValue(new Response(JSON.stringify([item]), { status: 200 }));

    await expect(catalogService.list()).resolves.toEqual([item]);
    expect(fetchBff).toHaveBeenCalledWith("/api/catalog", undefined);
  });

  it("saves the whole catalog with a PUT", async () => {
    fetchBff.mockResolvedValue(new Response(JSON.stringify([item]), { status: 200 }));

    await catalogService.save([input]);

    expect(fetchBff).toHaveBeenCalledWith("/api/catalog", {
      method: "PUT",
      body: JSON.stringify({ items: [input] }),
    });
  });

  it("surfaces the API error code", async () => {
    fetchBff.mockResolvedValue(new Response(JSON.stringify({ code: "catalog_invalid" }), { status: 422 }));

    await expect(catalogService.save([input])).rejects.toMatchObject({ code: "catalog_invalid", status: 422 });
  });
});
