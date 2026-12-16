import { getRequestConfig } from "next-intl/server";
import { cookies } from "next/headers";
import { hasLocale } from "next-intl";
import { routing } from "./routing";

const localeCookieName = (typeof routing.localeCookie === "object" && routing.localeCookie.name) || "NEXT_LOCALE";

export default getRequestConfig(async ({ requestLocale }) => {
  // The app proxy handles auth only, so next-intl's middleware never runs and
  // requestLocale is empty: fall back to the NEXT_LOCALE cookie set by the UI.
  const requestedLocale = await requestLocale;
  const cookieLocale = (await cookies()).get(localeCookieName)?.value;
  const candidate = hasLocale(routing.locales, requestedLocale) ? requestedLocale : cookieLocale;
  const locale = hasLocale(routing.locales, candidate) ? candidate : routing.defaultLocale;

  return {
    locale,
    timeZone: "America/Argentina/Buenos_Aires",
    messages: (await import(`../../messages/${locale}.json`)).default,
  };
});
