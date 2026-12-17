import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { IntakePanel, type Intake } from "./intake-panel";

const intake: Intake = {
  id: "intake-1",
  token: "intake-token",
  status: "in_progress",
  intakeUrl: "https://app.example/insumos/intake-token",
  requiredTotal: 2,
  requiredDone: 1,
  submittedAt: null,
  approvedAt: null,
  items: [
    { id: "item-1", category: "identity", label: "Logo del cliente", value: "/api/public/files/abc?token=intake-token", status: "received", isRequired: true },
    { id: "item-2", category: "identity", label: "Misión", value: null, status: "pending", isRequired: true },
    { id: "item-3", category: "texts", label: "Sitio actual", value: "https://example.com", status: "approved", isRequired: false },
  ],
};

describe("IntakePanel", () => {
  it("groups items by category and links uploaded files", () => {
    render(<IntakePanel intake={intake} canManage onItemStatus={vi.fn()} onReview={vi.fn()} />);

    expect(screen.getByText("Identidad corporativa")).toBeInTheDocument();
    expect(screen.getByText("Textos")).toBeInTheDocument();
    expect(screen.getByText("1/2 obligatorios")).toBeInTheDocument();
    expect(screen.getByText("Ver archivo")).toHaveAttribute("href", "/api/public/files/abc?token=intake-token");
    expect(screen.getByText("https://example.com")).toHaveAttribute("href", "https://example.com");
  });

  it("calls the item status callback and collapses a category", () => {
    const onItemStatus = vi.fn();
    render(<IntakePanel intake={intake} canManage onItemStatus={onItemStatus} onReview={vi.fn()} />);

    fireEvent.click(screen.getAllByText("Aprobar")[0]);
    expect(onItemStatus).toHaveBeenCalledWith("item-1", "approved");

    const toggle = screen.getByRole("button", { name: /Textos/ });
    fireEvent.click(toggle);
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText("https://example.com")).toBeNull();
  });

  it("hides the management actions in read-only mode", () => {
    render(<IntakePanel intake={intake} canManage={false} onItemStatus={vi.fn()} onReview={vi.fn()} />);

    expect(screen.queryByText("Aprobar")).toBeNull();
    expect(screen.queryByText("No aplica")).toBeNull();
    expect(screen.queryByText("Reabrir")).toBeNull();
    expect(screen.queryByRole("button", { name: "Aprobar insumos" })).toBeNull();
    // The client link stays available for read-only roles.
    expect(screen.getByLabelText("Enlace de insumos del cliente")).toHaveValue("https://app.example/insumos/intake-token");
  });
});
