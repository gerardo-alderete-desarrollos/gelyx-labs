import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { Hero } from "./hero";

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: vi.fn() }) }));
vi.mock("next-themes", () => ({ useTheme: () => ({ resolvedTheme: "light", setTheme: vi.fn() }) }));

class MockIntersectionObserver {
  observe() {}
  disconnect() {}
  unobserve() {}
}
vi.stubGlobal("IntersectionObserver", MockIntersectionObserver);

describe("Hero", () => {
  it("offers the shared menu plus language and theme selection", () => {
    render(<Hero />);

    const navigation = screen.getByRole("navigation", { name: "Navegación principal" });
    for (const label of ["Servicios", "Portafolio", "Precios", "Cotizador", "Proceso", "Cotización"]) {
      expect(navigation).toHaveTextContent(label);
    }
    expect(screen.getByLabelText("Idioma")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Alternar tema" })).toBeInTheDocument();
  });
});
