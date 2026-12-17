# Integraciones de Gelyx AI

## 1. OpenAI (Responses API)

- **Tipo**: proveedor de IA principal, detrás de `IAIProvider` (implementación en
  Infrastructure con `HttpClient`, consistente con los demás proveedores del proyecto).
- **Endpoint base**: `https://api.openai.com/v1` (configurable para pruebas).
- **Uso**: `POST /v1/responses` con `model`, `instructions`, `input`, `tools`,
  `max_output_tokens` y `stream` cuando el canal lo soporte.
- **Function calling**: el orquestador recibe `function_call` del modelo, valida y ejecuta
  la tool, devuelve `function_call_output` y repite hasta respuesta final o máximo de
  iteraciones.
- **Modelo**: configurable en settings (`Ai:OpenAi:Model` o `AgentConfig.Model`). Los
  modelos y precios vigentes se revisan al integrar, no se fijan aquí.
- **Telemetría**: `usage.input_tokens` / `usage.output_tokens` → `AIUsageRecord` con
  costo estimado según tabla de precios configurable.
- **Errores y límites**: timeout, reintentos con backoff para 429/5xx, circuit breaker,
  y mensaje al usuario cuando el proveedor no está disponible.
- **Seguridad**: la API key vive solo en el backend (`OPENAI_API_KEY` /
  `Ai__OpenAi__ApiKey`). El navegador nunca la ve.

## 2. WhatsApp Business Cloud API (Meta)

- **Tipo**: canal conversacional del agente comercial.
- **Recepción**: webhook `POST /api/v1/gelyx-ai/whatsapp/webhook`.
  - Verificación inicial: `GET` con `hub.mode=subscribe`, `hub.verify_token` y
    devolución del `hub.challenge`.
  - Firma: `X-Hub-Signature-256 = sha256=<HMAC-SHA256(app_secret, raw_body)>` validada en
    tiempo constante.
  - Payload normalizado (`messages[]`, `statuses[]`), deduplicado por id de mensaje
    (`WebhookEvent.ExternalEventId`).
  - **Nunca** se ejecuta IA en la petición del webhook: se encola (`OutboxMessage`) y se
    responde 200 rápido.
- **Procesamiento**: `BackgroundService` consume el outbox, recupera el historial y llama
  al orquestador.
- **Envío**: `IWhatsAppSender` (ya existe `WhatsAppCloudSender` en la API) con reintentos
  y registro de estados de entrega (`sent`, `delivered`, `read`, `failed`).
- **Ventana de servicio (24 h)**: dentro de la ventana respuestas libres; fuera se usan
  plantillas aprobadas por Meta.
- **Configuración**: `WhatsApp__PhoneNumberId`, `WhatsApp__AccessToken`,
  `WhatsApp__AppSecret`, `WhatsApp__VerifyToken` (solo entorno).

## 3. Servicios internos reutilizados

| Servicio | Uso |
|---|---|
| `ILeadsRepository` / `CreateLeadCommand` | Alta de prospectos desde el agente comercial con las reglas existentes. |
| `INotificationService` | Aviso interno al equipo de nuevo prospecto o transferencia a humano. |
| `IEmailQueue` | Correos transaccionales (bienvenida, seguimiento) cuando se autoricen. |
| `IAuditLogger` | Auditoría de acciones sensibles. |
| `IAppSettingsService` | Parámetros del módulo (modelo, límites, prompts administrables). |
| `StoredFile` | Documentos de conocimiento cargados por archivo (si se habilita). |

## 4. Pagos (no integra en esta línea)

Gelyx AI no procesa pagos; si el agente comercial guía a un prospecto, solo registra el
lead o solicita contacto humano. La facturación/pagos viven en sus propios módulos.

## 5. Modo sin costo (mientras no haya OpenAI)

- Interfaz `IAIProvider` implementada sobre API compatible con OpenAI (chat completions):
  - Desarrollo: Ollama local (`http://localhost:11434/v1`) sin costo.
  - Producción/demo: modelos gratuitos de OpenRouter o Gemini free tier (API key gratuita).
  - Tests: `FakeAiProvider` determinista, sin red.
- El adaptador de OpenAI Responses API se agrega cuando se contrate la cuenta; el modelo y
  la base URL se cambian por configuración (ver ADR-0006).

## 6. WhatsApp (estado)

- Número dedicado: **56 6507 6883**.
- Cuenta de WhatsApp Business / Meta: **pendiente**. Sin credenciales, `ChannelConnection`
  queda `disabled` y no se procesan mensajes entrantes.
- La implementación del webhook y el outbox no depende de las credenciales (se prueba con
  firma simulada en tests).

## 7. Variables de entorno (nombres)

```
OPENAI_API_KEY=
AI__OPENAI__MODEL=
AI__OPENAI__BASEURL=
AI__OPENAI__MAXOUTPUTTOKENS=
WHATSAPP__PHONENUMBERID=
WHATSAPP__ACCESSTOKEN=
WHATSAPP__APPSECRET=
WHATSAPP__VERIFYTOKEN=
AI__WEBCHAT__SESSION_SECRET=
```

Sin valores reales en el repositorio; `.env.example` solo documenta los nombres.
