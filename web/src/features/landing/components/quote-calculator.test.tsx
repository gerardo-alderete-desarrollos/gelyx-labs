import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { QuoteCalculator } from "./quote-calculator";

class MockIntersectionObserver {
  observe() {}
  unobserve() {}
  disconnect() {}
}

const catalog = {
  packages: [{ id: "landing", name: "Landing Editada", price: 3500 }],
  extras: [{ id: "extra-personalizado", name: "SEO editado", price: 1500 }],
  supportPlans: [],
};

describe("QuoteCalculator", () => {
  beforeEach(() => {
    vi.stubGlobal("IntersectionObserver", MockIntersectionObserver);
  });

  it("prices the selection with the catalog received from the API", () => {
    render(<QuoteCalculator catalog={catalog} />);

    expect(screen.getAllByText("Landing Editada").length).toBeGreaterThan(0);
    expect(screen.getByText("$3,500")).toBeInTheDocument();
    expect(screen.queryByText("Plan de soporte (opcional)")).not.toBeInTheDocument();
  });

  it("adds the catalog price of a selected extra", () => {
    render(<QuoteCalculator catalog={catalog} />);

    fireEvent.click(screen.getByRole("checkbox", { name: /SEO editado/ }));

    expect(screen.getByText("$5,000")).toBeInTheDocument();
  });

  it("lets the client choose no support plan", () => {
    render(<QuoteCalculator catalog={{ ...catalog, supportPlans: [{ id: "esencial", name: "Esencial", price: 490 }] }} />);

    expect(screen.queryByRole("checkbox", { name: /Plan mantenimiento mensual/ })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /Esencial/ }));
    expect(screen.getByRole("checkbox", { name: /Plan mantenimiento mensual/ })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /Sin soporte/ }));
    expect(screen.queryByRole("checkbox", { name: /Plan mantenimiento mensual/ })).not.toBeInTheDocument();
  });

  it("falls back to the local catalog when the API is not available", () => {
    render(<QuoteCalculator catalog={null} />);

    expect(screen.getAllByText("Landing Express").length).toBeGreaterThan(0);
    expect(screen.getByText("$2,990")).toBeInTheDocument();
  });
});
