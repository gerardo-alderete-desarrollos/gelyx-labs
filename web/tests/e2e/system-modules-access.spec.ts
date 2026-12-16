import { expect, test, type BrowserContext, type Page } from "@playwright/test";

const adminEmail = process.env.E2E_ADMIN_EMAIL;
const adminPassword = process.env.E2E_ADMIN_PASSWORD;
const apiBaseUrl = (process.env.API_BASE_URL ?? "http://localhost:5000/api/v1").replace(/\/+$/, "");

type Tokens = { accessToken: string; refreshToken: string };

/**
 * A standard user must never reach the system modules (users, roles,
 * permissions, audit) through a direct URL, only through the menu.
 */
test("Un usuario estándar no entra a los módulos de sistema por URL directa", async ({ page, context, baseURL }) => {
  test.skip(!adminEmail || !adminPassword, "Configura E2E_ADMIN_EMAIL y E2E_ADMIN_PASSWORD para ejecutar el flujo integrado.");
  test.setTimeout(180_000);
  const stamp = `${Date.now()}-${Math.random().toString(16).slice(2, 8)}`;

  await signInAsAdmin(page, adminEmail!, adminPassword!);
  await page.goto("/dashboard/users");
  const user = await createUser(page, `system-access-${stamp}@example.test`, "Usuario");
  await assertSystemModulesDenied(page, context, baseURL!, user.email, user.temporaryPassword);
});

async function signInAsAdmin(page: Page, email: string, password: string) {
  await page.goto("/login");
  await page.waitForLoadState("networkidle");
  await page.getByLabel("Correo electrónico").fill(email);
  await page.getByLabel("Contraseña", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Iniciar sesión" }).click();
  await expect(page).toHaveURL(/\/(?:change-password|dashboard)(?:$|\/)/);
  if (new URL(page.url()).pathname === "/change-password") {
    const newPassword = `E2eAdmin-${Date.now()}Aa1!`;
    await page.getByLabel("Contraseña actual").fill(password);
    await page.getByLabel("Nueva contraseña", { exact: true }).fill(newPassword);
    await page.getByLabel("Confirma la nueva contraseña", { exact: true }).fill(newPassword);
    await page.getByRole("button", { name: "Cambiar contraseña" }).click();
    await expect(page).toHaveURL(/\/login\?reason=password-changed/);
    await page.getByLabel("Correo electrónico").fill(email);
    await page.getByLabel("Contraseña", { exact: true }).fill(newPassword);
    await page.getByRole("button", { name: "Iniciar sesión" }).click();
  }
  await expect(page).toHaveURL(/\/dashboard(?:$|\/)/);
}

async function createUser(page: Page, email: string, roleName: string) {
  await page.getByRole("button", { name: "Crear usuario" }).first().click();
  const dialog = page.getByRole("dialog", { name: "Crear usuario" });
  await dialog.getByLabel("Nombre completo").fill(`Prueba ${roleName}`);
  await dialog.getByLabel("Correo electrónico").fill(email);
  await dialog.getByLabel(roleName, { exact: true }).check();
  await dialog.getByRole("button", { name: "Crear usuario" }).click();
  const passwordDialog = page.getByRole("dialog", { name: "Contraseña temporal" });
  const temporaryPassword = await passwordDialog.locator("code").innerText();
  await passwordDialog.getByRole("button", { name: "Listo" }).click();
  return { email, temporaryPassword };
}

async function getTokens(email: string, password: string): Promise<Tokens> {
  const response = await fetch(`${apiBaseUrl}/auth/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ email, password }),
  });
  if (!response.ok) throw new Error(`La API rechazó el inicio de sesión de prueba (${response.status}).`);
  const body: unknown = await response.json();
  if (typeof body !== "object" || body === null || !("accessToken" in body) || !("refreshToken" in body)) {
    throw new Error("La respuesta de login de prueba no contiene tokens.");
  }
  return { accessToken: String(body.accessToken), refreshToken: String(body.refreshToken) };
}

async function clearMandatoryPasswordChange(email: string, temporaryPassword: string) {
  const firstTokens = await getTokens(email, temporaryPassword);
  const newPassword = `E2e-${Date.now()}-NewAa1!`;
  const response = await fetch(`${apiBaseUrl}/auth/change-password`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${firstTokens.accessToken}`,
    },
    body: JSON.stringify({
      currentPassword: temporaryPassword,
      newPassword,
      refreshToken: firstTokens.refreshToken,
    }),
  });
  if (!response.ok) throw new Error(`No se pudo completar el cambio de contraseña de prueba (${response.status}).`);
  return getTokens(email, newPassword);
}

async function assertSystemModulesDenied(
  page: Page,
  context: BrowserContext,
  baseURL: string,
  email: string,
  temporaryPassword: string,
) {
  const tokens = await clearMandatoryPasswordChange(email, temporaryPassword);
  await context.clearCookies();
  await context.addCookies([
    { name: "gelyx-labs_access", value: tokens.accessToken, url: baseURL, httpOnly: true, sameSite: "Lax" },
    { name: "gelyx-labs_refresh", value: tokens.refreshToken, url: baseURL, httpOnly: true, sameSite: "Lax" },
  ]);
  await page.goto("/dashboard");
  await expect(page.getByRole("link", { name: "Perfil", exact: true })).toBeVisible();
  for (const linkName of ["Usuarios", "Roles", "Permisos", "Auditoría"]) {
    await expect(page.getByRole("link", { name: linkName, exact: true })).toHaveCount(0);
  }
  for (const route of ["users", "roles", "permissions", "audit"]) {
    await page.goto(`/dashboard/${route}`);
    // Dev mode compiles each route on its first visit; the audit route alone took ~20s.
    await expect(page).toHaveURL(/\/403$/, { timeout: 60_000 });
  }
  await context.clearCookies();
}
