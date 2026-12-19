import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChatMarkdown } from "./chat-markdown";

describe("ChatMarkdown", () => {
  it("renders headings, bold, lists, quotes and tables as elements", () => {
    render(<ChatMarkdown content={`### Paquetes

| Paquete | Precio |
|---------|--------|
| *Landing Express* | *$2 990* |
| Web Corporativa | $6 990 |

> ¿Cuánto cuesta?
- Opción simple: **Landing**
- Opción completa: **Web**

---

Texto final con \`código\`.`} />);

    expect(screen.getByText("Paquetes")).toBeInTheDocument();
    expect(screen.getByRole("table")).toBeInTheDocument();
    expect(screen.getByText("Landing Express")).toBeInTheDocument();
    expect(screen.getByText("$6 990")).toBeInTheDocument();
    expect(screen.getByText("¿Cuánto cuesta?")).toBeInTheDocument();
    expect(screen.getAllByRole("listitem")).toHaveLength(2);
    expect(screen.getByText("Landing").tagName).toBe("STRONG");
    expect(screen.getByText("código").tagName).toBe("CODE");
    expect(screen.queryByText("| Paquete | Precio |")).toBeNull();
  });

  it("renders plain paragraphs without markdown noise", () => {
    render(<ChatMarkdown content={"Hola, ¿en qué te ayudo?\n\nSegunda línea."} />);
    expect(screen.getByText("Hola, ¿en qué te ayudo?")).toBeInTheDocument();
    expect(screen.getByText("Segunda línea.")).toBeInTheDocument();
  });
});
