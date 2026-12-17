import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { Sidebar } from "./sidebar";

vi.mock("next/link", () => ({
  default: ({ href, children, ...props }: { href: string; children: React.ReactNode }) => (
    <a href={href} {...props}>{children}</a>
  ),
}));

const modules = [
  { key: "users", name: "Usuarios", icon: "users", route: "/dashboard/users", sortOrder: 2 },
  { key: "dashboard", name: "Panel", icon: "layout-dashboard", route: null, sortOrder: 1 },
];

describe("Sidebar", () => {
  it("renders every module in order and closes when one is selected", () => {
    const onClose = vi.fn();
    render(<Sidebar modules={modules} isOpen onClose={onClose} />);

    const links = screen.getAllByRole("link").filter((link) => link.textContent?.includes("Usuarios") || link.textContent?.includes("Panel"));
    expect(links[0]).toHaveTextContent("Panel");
    expect(links[0]).toHaveAttribute("href", "/dashboard/dashboard");
    expect(links[1]).toHaveAttribute("href", "/dashboard/users");

    fireEvent.click(links[1]);
    expect(onClose).toHaveBeenCalled();
  });

  it("closes the mobile drawer with Escape", () => {
    const onClose = vi.fn();
    render(<Sidebar modules={modules} isOpen onClose={onClose} />);
    fireEvent.keyDown(window, { key: "Escape" });
    expect(onClose).toHaveBeenCalled();
  });
});
