"use client";

import { useQuery } from "@tanstack/react-query";
import { catalogService } from "@/features/catalog/services/catalog.service";

export const catalogQueryKey = ["catalog"] as const;

export function useCatalog() {
  return useQuery({ queryKey: catalogQueryKey, queryFn: catalogService.list });
}
