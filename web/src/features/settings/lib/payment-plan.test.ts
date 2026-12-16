import { describe, expect, it } from "vitest";
import { fallbackPaymentPlan, parsePaymentPlan, serializePaymentPlan } from "./payment-plan";

describe("payment plan template", () => {
  it("parses a stored template", () => {
    const plan = parsePaymentPlan(JSON.stringify([{ concept: "Anticipo", percentage: 60, triggerType: "status", triggerStatus: "accepted" }]));

    expect(plan).toEqual([{ concept: "Anticipo", percentage: 60, triggerType: "status", triggerStatus: "accepted" }]);
  });

  it("falls back to the default plan for invalid values", () => {
    expect(parsePaymentPlan(undefined)).toEqual(fallbackPaymentPlan);
    expect(parsePaymentPlan("not-json")).toEqual(fallbackPaymentPlan);
    expect(parsePaymentPlan("[]")).toEqual(fallbackPaymentPlan);
  });

  it("serializes only complete rows and clears status for non-status triggers", () => {
    const plan = serializePaymentPlan([
      { concept: "  Anticipo  ", percentage: 50, triggerType: "status", triggerStatus: "accepted" },
      { concept: "Manual", percentage: 50, triggerType: "manual", triggerStatus: "delivery" },
      { concept: "  ", percentage: 10, triggerType: "manual", triggerStatus: null },
      { concept: "Cero", percentage: 0, triggerType: "manual", triggerStatus: null },
    ]);

    expect(plan).toEqual([
      { concept: "Anticipo", percentage: 50, triggerType: "status", triggerStatus: "accepted" },
      { concept: "Manual", percentage: 50, triggerType: "manual", triggerStatus: null },
    ]);
  });
});
