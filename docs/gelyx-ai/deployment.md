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
AI__OPENAI__INPUTPRICEPERMILLIONTOKENS=
AI__OPENAI__OUTPUTPRICEPERMILLIONTOKENS=
AI__DAILYCOSTALERTUSD=
AI__RETENTIONDAYS=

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

## 8. Runbook de operación

### Logs y salud
- API: logs de Render (`render logs -r srv-dbvqpd3m8hqs738n7o10`). Buscar `Gelyx AI outbox batch failed`,
  `Gelyx AI retention job failed` o errores de proveedor.
- Salud: `GET /health` (valida la base de datos).

### Alertas recomendadas
- Errores 5xx o `ai_provider_*` sostenidos en la API.
- Consumo de IA: revisar `GET /api/v1/gelyx-ai/metrics` (tokens y costo estimado) en el panel de Gelyx AI.
- Outbox atascado: mensajes `pending`/`processing` > 15 min (consultar `outbox_messages`).
- Límite de gasto de la cuenta del proveedor de IA configurado en su panel.

### Rotación de secretos
1. Generar la nueva clave en el panel del proveedor (OpenAI/OpenRouter, Meta).
2. Actualizarla en Render (`Ai__OpenAi__ApiKey`, `WhatsApp__AccessToken`, `WhatsApp__AppSecret`,
   `WhatsApp__VerifyToken`).
3. Redesplegar (las variables de entorno se leen al iniciar).
4. Revocar la anterior en el proveedor.

### WhatsApp
- Verificación del webhook: Meta llama `GET .../whatsapp/webhook?hub.mode=subscribe&hub.verify_token=...`;
  el token debe coincidir con `WhatsApp__VerifyToken`.
- Firma inválida (401): revisar `WhatsApp__AppSecret` contra el app secret de Meta.
- Sin respuestas: revisar el outbox y la ventana de 24 h (`whatsapp_window_closed`).

### Retención de datos
- `Ai:RetentionDays` (default 365). El servicio diario archiva conversaciones vencidas,
  blanquea mensajes y datos de contacto.

### Rollback
- API: `render deploys create <serviceId> --commit <commit-anterior>` o el dashboard.
- Web: `vercel rollback` en el proyecto.
- Base de datos: migraciones hacia adelante; respaldo Neon antes de cambios de esquema.

