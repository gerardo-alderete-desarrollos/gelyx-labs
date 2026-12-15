"use client";

import { catalogSchema } from "@/features/catalog/schemas/catalog.schema";
import type { CatalogItem, CatalogItemInput } from "@/features/catalog/types/catalog.types";
import { fetchBff } from "@/lib/api/browser-client";

export class CatalogRequestError extends Error {
  constructor(readonly code: string, readonly status: number) {
    super(code);
  }
}

async function request(path: string, init?: RequestInit): Promise<CatalogItem[]> {
  const response = await fetchBff(path, init);
  const body: unknown = await response.json().catch(() => null);
  if (!response.ok) {
    const code = typeof body === "object" && body !== null && "code" in body && typeof body.code === "string"
      ? body.code
      : "request_failed";
    throw new CatalogRequestError(code, response.status);
  }
  return catalogSchema.parse(body);
}

export const catalogService = {
  list: () => request("/api/catalog"),
  save: (items: CatalogItemInput[]) => request("/api/catalog", {
    method: "PUT",
    body: JSON.stringify({ items }),
  }),
};
