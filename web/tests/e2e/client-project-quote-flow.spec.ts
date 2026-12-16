import { expect, test } from "@playwright/test";

const adminEmail = process.env.E2E_ADMIN_EMAIL;
const adminPassword = process.env.E2E_ADMIN_PASSWORD;

/**
 * Full commercial flow up to the payment plan: public quote request, client
 * project, final quote with milestones. Digital signatures need the OTP email,
 * so they are covered by the API tests instead.
 */
test("Solicitud pública → proyecto → cotización final con hitos de pago", async ({ page }) => {
  test.skip(!adminEmail || !adminPassword, "Configura E2E_ADMIN_EMAIL y E2E_ADMIN_PASSWORD para ejecutar el flujo integrado.");
  test.setTimeout(240_000);
  const stamp = Date.now();
  const company = `E2E SA ${stamp}`;
  const leadEmail = `e2e-lead-${stamp}@example.test`;

  // 1. Public quote request.
  await page.goto("/cotizador");
  const quoteForm = page.locator("form").filter({ has: page.getByPlaceholder("Nombre completo *") });
  await quoteForm.getByPlaceholder("Nombre completo *").fill("Lead E2E");
  await quoteForm.getByPlaceholder("Correo *").fill(leadEmail);
  await quoteForm.getByPlaceholder("WhatsApp / Teléfono *").fill("5512345678");
  await quoteForm.getByPlaceholder("Empresa (opcional)").fill(company);
  // The budget input also exposes the combobox role (datalist), so target the selects directly.
  await quoteForm.locator("select").nth(0).selectOption("sistema");
  await quoteForm.locator("select").nth(1).selectOption("1-3m");
  await quoteForm.getByPlaceholder(/Cuéntanos tu proyecto/).fill("Solicitud de prueba automatizada con Playwright.");
  await quoteForm.getByRole("checkbox").last().check();
  await quoteForm.getByRole("button", { name: "Solicitar cotización" }).click();
  await expect(page.getByText(/Recibimos tu solicitud/)).toBeVisible();

  // 2. Admin creates the project from the new lead.
  await page.goto("/login");
  await page.getByLabel("Correo electrónico").fill(adminEmail!);
  await page.getByLabel("Contraseña", { exact: true }).fill(adminPassword!);
  await page.getByRole("button", { name: "Iniciar sesión" }).click();
  await expect(page).toHaveURL(/\/dashboard(?:$|\/)/);

  await page.goto("/dashboard/client-projects");
  await page.getByLabel("Lead").selectOption({ label: `Lead E2E · ${leadEmail}` });
  await page.getByRole("button", { name: "Crear proyecto + insumos" }).click();
  await expect(page.getByText("Proyecto creado con plantilla de insumos")).toBeVisible();

  // 3. The project detail shows the lifecycle stepper and next step.
  await expect(page.getByRole("heading", { name: company })).toBeVisible();
  await expect(page.getByText("Siguiente paso:")).toBeVisible();

  // 4. Final quote: one item and the default payment plan.
  await page.getByPlaceholder("Concepto").first().fill("Landing E2E");
  await page.getByPlaceholder("Cant.").fill("1");
  await page.getByPlaceholder("P. unitario").fill("10000");
  await expect(page.getByText(/Total \$\s*11,600/)).toBeVisible();
  await page.getByRole("button", { name: "Guardar cotización" }).click();
  await expect(page.getByText("Cotización final guardada")).toBeVisible();

  // 5. Quote and milestones were persisted and the plan sums 100%.
  await expect(page.getByText(/GLX-C-\d{4}-\d+ · v\d+ · Borrador/)).toBeVisible();
  await expect(page.getByText(/Suma: 100\.00%/)).toBeVisible();
  await expect(page.getByRole("progressbar")).toBeVisible();
  await expect(page.getByText(/50% · \$5,800/)).toBeVisible();
});
