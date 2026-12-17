import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import InsumosPage from "./page";

vi.mock("next/navigation", () => ({
  useParams: () => ({ token: "intake-token" }),
  useSearchParams: () => new URLSearchParams(),
}));

const intake = {
  projectName: "Proyecto",
  status: "open",
  isSubmitted: false,
  items: [
    { id: "item-1", category: "identity", key: "k1", label: "Nombre", value: null, status: "pending", isRequired: true, sortOrder: 0 },
    { id: "item-2", category: "identity", key: "k2", label: "Correo", value: "ana@example.com", status: "pending", isRequired: true, sortOrder: 1 },
  ],
};

describe("InsumosPage", () => {
  it("shows the uploaded file name in the item input", async () => {
    const singleIntake = {
      projectName: "Proyecto",
      status: "open",
      isSubmitted: false,
      items: [
        { id: "item-1", category: "identity", key: "k1", label: "Nombre", value: null, status: "pending", isRequired: true, sortOrder: 0 },
      ],
    };
    const uploadResponse = {
      id: "item-1",
      category: "identity",
      key: "k1",
      label: "Nombre",
      value: "/api/public/files/abc?token=intake-token",
      status: "received",
      isRequired: true,
      sortOrder: 0,
    };
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify(singleIntake), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify(uploadResponse), { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);
    render(<InsumosPage />);

    await screen.findByText("Nombre");
    const fileInput = document.querySelector('input[type="file"]') as HTMLInputElement;
    fireEvent.change(fileInput, { target: { files: [new File(["contenido"], "documento.pdf", { type: "application/pdf" })] } });

    expect(await screen.findByDisplayValue("documento.pdf")).toBeInTheDocument();
    vi.unstubAllGlobals();
  });

  it("shows a missing-required message under the incomplete required item and a visible select file button", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response(JSON.stringify(intake), { status: 200 })));
    render(<InsumosPage />);

    expect(await screen.findByText("Nombre")).toBeInTheDocument();
    expect(screen.getByText("Este insumo obligatorio está vacío: sube un archivo o escribe un enlace.")).toBeInTheDocument();
    expect(screen.getAllByText(/Este insumo obligatorio está vacío/).length).toBe(1);
    expect(screen.getAllByRole("button", { name: "Seleccionar archivo" }).length).toBe(2);
    expect(screen.getAllByText("Arrastra el archivo aquí").length).toBe(2);
    vi.unstubAllGlobals();
  });
});
