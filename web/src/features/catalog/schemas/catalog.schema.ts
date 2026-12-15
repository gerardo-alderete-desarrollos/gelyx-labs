import { z } from "zod";

export const catalogItemSchema = z.object({
  id: z.string().uuid(),
  kind: z.enum(["package", "extra", "support"]),
  key: z.string().min(1),
  name: z.string().min(1),
  price: z.number().nonnegative(),
  isActive: z.boolean(),
  sortOrder: z.number().int(),
});

export const catalogSchema = z.array(catalogItemSchema);

const publicCatalogEntrySchema = z.object({
  id: z.string().min(1),
  name: z.string().min(1),
  price: z.number().nonnegative(),
});

export const publicCatalogSchema = z.object({
  packages: z.array(publicCatalogEntrySchema),
  extras: z.array(publicCatalogEntrySchema),
  supportPlans: z.array(publicCatalogEntrySchema),
});
