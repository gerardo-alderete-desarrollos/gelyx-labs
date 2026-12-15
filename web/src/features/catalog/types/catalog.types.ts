export type CatalogKind = "package" | "extra" | "support";

export type CatalogItem = {
  id: string;
  kind: CatalogKind;
  key: string;
  name: string;
  price: number;
  isActive: boolean;
  sortOrder: number;
};

export type CatalogItemInput = Omit<CatalogItem, "id">;

export type PublicCatalogEntry = { id: string; name: string; price: number };

export type PublicCatalog = {
  packages: PublicCatalogEntry[];
  extras: PublicCatalogEntry[];
  supportPlans: PublicCatalogEntry[];
};
