import { expect, test } from "@playwright/test";

const adminEmail = process.env.E2E_ADMIN_EMAIL;
const adminPassword = process.env.E2E_ADMIN_PASSWORD;

test("El idioma del perfil se conserva después de recargar", async ({ page }) => {
  test.skip(!adminEmail || !adminPassword, "Configura E2E_ADMIN_EMAIL y E2E_ADMIN_PASSWORD para ejecutar el flujo integrado.");

  await page.goto("/login");
  await page.getByLabel("Correo electrónico").fill(adminEmail!);
  await page.getByLabel("Contraseña", { exact: true }).fill(adminPassword!);
  await page.getByRole("button", { name: "Iniciar sesión" }).click();
  await expect(page).toHaveURL(/\/(?:change-password|dashboard)(?:$|\/)/);
  await page.goto("/dashboard/profile");

  // The saved preference may already be in either language: normalize to English first.
  // Scope to the tab panel: the app header also has a language selector labelled "Idioma".
  const panel = () => page.getByRole("tabpanel", { name: /Preferencias|Preferences/ });
  await page.getByRole("tab", { name: /Preferencias|Preferences/ }).click();
  await panel().getByLabel(/Idioma|Language/).selectOption("en");
  await panel().getByRole("button", { name: /Guardar preferencias|Save preferences/ }).click();
  // Changing the locale requires a router refresh, which can take a few seconds in dev mode.
  await expect(page.getByRole("tab", { name: "Preferences" })).toBeVisible({ timeout: 15_000 });

  await page.reload();
  await expect(page.getByRole("tab", { name: "Preferences" })).toBeVisible({ timeout: 15_000 });

  await page.getByRole("tab", { name: "Preferences" }).click();
  await panel().getByLabel("Language").selectOption("es");
  await panel().getByRole("button", { name: "Save preferences" }).click();
  await expect(page.getByRole("tab", { name: "Preferencias" })).toBeVisible({ timeout: 15_000 });
});
