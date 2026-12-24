import { expect, test } from "@playwright/test";

const token = "e2etesttoken";

const quote = {
  projectName: "Acme",
  status: "sent",
  itemsJson: "[{\"concept\":\"Diseño web\",\"quantity\":1,\"unitPrice\":10000}]",
  subtotal: 10000,
  tax: 1600,
  total: 11600,
  depositAmount: 5800,
  conditions: "Condiciones particulares",
  documentHash: "abc123",
  signatures: [],
  canClientSign: false,
  canRegisterReceipt: false,
  bankLines: [],
  milestones: [],
  canClientReject: false,
  rejectionReason: null,
  estimatedDeliveryAt: "2027-03-15T00:00:00Z",
};

const contractHtml = `<!doctype html><html><body><h2>Anexo informativo</h2><p>no forma parte de la huella del documento firmado</p></body></html>`;

test("La página /firma muestra la cotización, la fecha estimada y el contrato con anexo", async ({ page }) => {
  await page.route("**/api/public/quotes/*", async (route) => {
    if (route.request().method() === "GET") {
      await route.fulfill({ json: quote });
    } else {
      await route.continue();
    }
  });
  await page.route("**/api/public/quotes/*/contract", (route) => route.fulfill({ contentType: "text/html", body: contractHtml }));

  await page.goto(`/firma/${token}`);

  await expect(page.getByRole("heading", { name: "Cotización final" })).toBeVisible();
  await expect(page.getByText("Proyecto: Acme")).toBeVisible();
  await expect(page.getByText("Diseño web")).toBeVisible();
  await expect(page.getByText("Subtotal")).toBeVisible();
  await expect(page.getByText(/Huella del documento/)).toBeVisible();
  await expect(page.getByText(/Entrega estimada:/)).toBeVisible();
  await expect(page.getByRole("button", { name: "Imprimir / Guardar PDF" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Abrir versión imprimible" })).toBeVisible();

  const iframe = page.locator("iframe").first();
  await expect(iframe).toHaveAttribute("src", new RegExp(`/api/public/quotes/${token}/contract$`));
  const contractFrame = page.frameLocator("iframe");
  await expect(contractFrame.getByText("Anexo informativo")).toBeVisible();
  await expect(contractFrame.getByText(/no forma parte de la huella/)).toBeVisible();
});
