# Despliegue de Gelyx AI

## 1. Infraestructura (la existente, sin añadir servicios)

| Componente | Plataforma | Notas |
|---|---|---|
| API (.NET 10) | Render, servicio `gelyx-labs-api` | Mismo contenedor; Gelyx AI es un módulo |
| Web (Next.js) | Vercel, proyecto `gelyxs-labs` | Widget y panel en el mismo deploy |
| Base de datos | Neon PostgreSQL | Migraciones EF al arrancar la API |
| DNS | Cloudflare | Sin cambios |
| Correo transaccional | Resend (vía `EmailOptions`) | Solo si se envía correo |

## 2. Variables de entorno

Solo nombres; los valores viven en Render/Vercel y nunca en el repo.

```
# IA (sin costo por ahora: base URL compatible con OpenAI, p. ej. Ollama local u OpenRouter free)
OPENAI_API_KEY=
AI__OPENAI__MODEL=
AI__OPENAI__BASEURL=
AI__OPENAI__MAXOUTPUTTOKENS=
AI__OPENAI__TIMEOUTSECONDS=

# WhatsApp Cloud API (cuenta Business pendiente; número dedicado 56 6507 6883)
WHATSAPP__PHONENUMBERID=
WHATSAPP__ACCESSTOKEN=
WHATSAPP__APPSECRET=
WHATSAPP__VERIFYTOKEN=
WHATSAPP__APIVERSION=

# Chat web
AI__WEBCHAT__SESSION_SECRET=
```

- En Render se cargan como variables de entorno del servicio (o secret file).
- En Vercel solo lo que el navegador necesite (ninguna clave de IA: todo pasa por el BFF).
- `.env.example` documenta los nombres con valores vacíos.

## 3. Migraciones

- Se generan con `dotnet ef migrations add <Nombre>` usando
  `ConnectionStrings__Default` de un Postgres local (Docker) y se aplican al arrancar la
  API (`DatabaseInitializer`).
- Prohibidas migraciones destructivas sin respaldo verificado (`infra/RESTORE.md`).
- La migración de Gelyx AI se agrega en la Fase 1; en Fase 0 no hay migraciones.

## 4. Feature flags

Los flags existentes (`flags.*` en settings) permiten activar Gelyx AI por entorno:
por ejemplo `flags.gelyx-ai=false` hasta la aprobación de cada fase.

## 5. Observabilidad

- Logs estructurados (Serilog) sin secretos ni mensajes completos.
- Métricas de uso de IA por workspace (`AIUsageRecord`) y alertas de costo.
- Health check existente `/health` (valida base de datos).

## 6. Rollback

- Render: redeploy del commit anterior desde el CLI (`render deploys create`) o el
  dashboard.
- Vercel: `vercel rollback` al deployment previo.
- Base de datos: migraciones hacia adelante reversibles; respaldo Neon/PITR antes de
  cambios de esquema grandes.

## 7. Restricción de esta fase

Fase 0 no despliega nada nuevo: solo documentación. Cualquier despliegue de producción
requiere autorización explícita.
