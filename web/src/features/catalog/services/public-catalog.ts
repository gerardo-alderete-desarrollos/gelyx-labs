import "server-only";

import { apiFetch } from "@/lib/api/client";
import { publicCatalogSchema } from "@/features/catalog/schemas/catalog.schema";
import type { PublicCatalog } from "@/features/catalog/types/catalog.types";

/**
 * Reads the public catalog for the landing. Returns null when the API is
 * unreachable so the calculator can fall back to its local defaults.
 */
export async function getPublicCatalog(): Promise<PublicCatalog | null> {
  try {
    const response = await apiFetch("catalog/public");
    if (!response.ok) return null;
    const parsed = publicCatalogSchema.safeParse(await response.json());
    return parsed.success ? parsed.data : null;
  } catch {
    return null;
  }
}
