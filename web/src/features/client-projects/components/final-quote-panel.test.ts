import { describe, expect, it } from "vitest";
import { suggestedQuoteItems } from "./final-quote-panel";

describe("suggestedQuoteItems", () => {
  it("builds line items from the package and extras of the client pre-quote", () => {
    const quoteJson = JSON.stringify({
      packageName: "Sitio web",
      basePrice: 15000,
      extras: [
        { id: "ai-agents", label: "Integración de agentes de IA", price: 4900 },
        { id: "logo", label: "Diseño de logo", price: 5000 },
      ],
    });

    expect(suggestedQuoteItems(quoteJson)).toEqual([
      { concept: "Sitio web", quantity: 1, unitPrice: 15000 },
      { concept: "Integración de agentes de IA", quantity: 1, unitPrice: 4900 },
      { concept: "Diseño de logo", quantity: 1, unitPrice: 5000 },
    ]);
  });

  it("ignores empty values, zero prices and invalid json", () => {
    expect(suggestedQuoteItems(null)).toEqual([]);
    expect(suggestedQuoteItems("not json")).toEqual([]);
    expect(suggestedQuoteItems(JSON.stringify({ basePrice: 0, extras: [{ label: "", price: 100 }, { label: "Extra gratis", price: 0 }] }))).toEqual([]);
  });
});
