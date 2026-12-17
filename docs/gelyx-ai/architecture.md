# Arquitectura de Gelyx AI

## 1. Contexto

Gelyx AI se construye como **módulo del monolito modular existente** (`api/` .NET 10 +
`web/` Next.js). No es un microservicio: reutiliza la autenticación, autorización por
permisos, auditoría, notificaciones, cola de correo y los servicios en segundo plano que
ya operan la plataforma.

```
                       ┌──────────────────────────────┐
                       │         GelyxLabs.Api        │
  Web chat (SSE) ─────▶│  GelyxAi endpoints          │
  WhatsApp webhook ───▶│  WhatsAppWebhook (firma)    │──── Outbox ────▶ BackgroundService
  Asistente admin ────▶│  (JWT + permisos)           │                      │
                       └──────────────┬───────────────┘                      │
                                      │                                      ▼
                       ┌──────────────▼───────────────┐          ┌──────────────────┐
                       │ GelyxLabs.Application        │          │ IAIProvider      │
                       │  IAgentOrchestrator          │─────────▶│ (OpenAI Responses│
                       │  IAiToolRegistry             │          │  API, HttpClient)│
                       │  Tools de negocio            │          └──────────────────┘
                       └──────────────┬───────────────┘
                                      │
                       ┌──────────────▼───────────────┐
                       │ GelyxLabs.Infrastructure     │
                       │  AiRepository, PAC de tools  │──────▶ PostgreSQL (Neon)
                       │  Outbox, WorkspaceContext    │        + pgvector (a validar)
                       └──────────────────────────────┘
```

## 2. Capas y dependencias

Igual que el resto de la solución, las dependencias apuntan hacia adentro:

| Capa | Qué aporta Gelyx AI |
|---|---|
| `GelyxLabs.Domain` | Entidades de IA (`Workspace`, `Conversation`, `Message`, `AgentConfig`, `ToolExecution`, `AIUsageRecord`, `FollowUpTask`, `KnowledgeDocument`, `KnowledgeChunk`, `WebhookEvent`, `OutboxMessage`). Sin dependencias externas. |
| `GelyxLabs.Application` | Contratos (`IAIProvider`, `IAgentOrchestrator`, `IAiToolRegistry`, `IConversationRepository`), handlers CQRS, validadores FluentValidation, tools de negocio, `GelyxAiModule : IModuleDefinition`. |
| `GelyxLabs.Infrastructure` | Implementaciones EF Core (`AiRepository`), cliente HTTP del proveedor de IA, búsqueda de conocimiento (pgvector o full-text), ejecución del outbox. |
| `GelyxLabs.Api` | Endpoints (`IEndpointGroup`), webhook de WhatsApp, SSE del chat, servicios en segundo plano (procesamiento de mensajes), configuración de opciones y rate limiting. |

## 3. Principios del módulo

- **Feature-based**: todo vive en `Features/GelyxAi/` (API) y `features/gelyx-ai/` (web),
  más las piezas transversales en los proyectos existentes.
- **Proveedor desacoplado**: `IAIProvider` es la única puerta hacia OpenAI. Cambiar de
  proveedor o modelo no toca el orquestador ni las tools.
- **El modelo no accede a datos directamente**: solo puede invocar tools registradas, y
  cada tool se implementa en `Application` como servicio autorizado con validaciones.
- **Historial propio**: las conversaciones y mensajes se persisten en PostgreSQL; la
  memoria del proveedor es solo de apoyo dentro de una solicitud.
- **Preparado para workspaces**: toda entidad de IA lleva `WorkspaceId`; la primera
  versión opera sobre el workspace único sembrado de Gelyx Labs (`gelyx-labs`).
- **Contratos extraíbles**: el módulo expone interfaces y eventos internos sin filtrar
  entidades de otras features a Domain, para poder separarlo a futuro si el volumen lo
  justifica.

## 4. Componentes principales

### 4.1 Orquestación (`IAgentOrchestrator`)

Responsabilidades:

1. Recibir `AgentRequest` (workspace, agente, conversación, mensaje, canal y actor).
2. Cargar historial reciente y resumen de la conversación desde la base.
3. Resolver el agente activo (`AgentConfig` + versión de instrucciones + tools habilitadas).
4. Construir el contexto: instrucciones del agente, catálogo/servicios autorizados y
   documentos de conocimiento recuperados (RAG).
5. Llamar a `IAIProvider` con las definiciones de tools permitidas.
6. Ejecutar el ciclo de function calling con un máximo de iteraciones configurable.
7. Validar y ejecutar cada tool a través de `IAiToolRegistry` (permisos, límites,
   idempotencia, auditoría).
8. Persistir mensajes, `ToolExecution` y `AIUsageRecord`.
9. Devolver la respuesta final (o streaming por SSE cuando el canal lo soporte).

### 4.2 Proveedor de IA (`IAIProvider`)

- Única responsabilidad: hablar con OpenAI Responses API (texto, streaming, tool calls,
  uso de tokens). Sin lógica de negocio.
- Configuración por opciones: `Ai:OpenAi:Model`, `Ai:OpenAi:MaxOutputTokens`,
  `Ai:OpenAi:TimeoutSeconds`; la API key solo desde variables de entorno.
- Errores normalizados (`AiProviderError`) para que el orquestador decida reintento,
  fallback o mensaje al usuario.

### 4.3 Registro de tools (`IAiToolRegistry`)

- Cada tool declara: nombre, descripción para el modelo, esquema JSON de entrada,
  permiso requerido, si requiere confirmación humana y un límite por conversación.
- La ejecución valida el esquema, resuelve el servicio de aplicación autorizado y
  registra la ejecución (`ToolExecution`) con entrada/salida (redactada), duración y error.
- Allowlist cerrada: el modelo no puede inventar tools ni parámetros fuera del esquema.

### 4.4 Canales

| Canal | Entrada | Salida |
|---|---|---|
| Chat web público | `POST /api/v1/gelyx-ai/chat` (sesión anónima firmada, rate limit) | SSE `/api/v1/gelyx-ai/chat/stream` o respuesta JSON |
| WhatsApp | `POST /api/v1/gelyx-ai/whatsapp/webhook` (firma `X-Hub-Signature-256`) | Envío vía `IWhatsAppSender` desde el outbox |
| Asistente admin | `POST /api/v1/gelyx-ai/assistant` (JWT + permiso `gelyx-ai.use`) | JSON / SSE |

El webhook de WhatsApp **solo valida, deduplica y encola** (`WebhookEvent` +
`OutboxMessage`); el procesamiento de IA ocurre en un `BackgroundService`, nunca dentro
de la petición del webhook.

### 4.5 Frontend (`web/`)

- `features/gelyx-ai/` con widgets, hooks y servicios.
- Widget flotante de chat en el layout público (con aviso de privacidad y consentimiento
  antes de guardar datos de contacto).
- Página de administración `/dashboard/gelyx-ai`: conversaciones, detalle, configuración
  de agentes/conocimiento, métricas de consumo.
- El navegador solo habla por el BFF (`/api/...` de Next.js), como el resto de la app.

## 5. Integración con la plataforma existente

| Pieza existente | Uso en Gelyx AI |
|---|---|
| `IModuleDefinition` | `GelyxAiModule` con permisos `gelyx-ai.*`; el menú se genera solo. |
| JWT + permisos por policy | Todas las rutas privadas; el asistente valida permisos en backend. |
| `IAuditLogger` | Timbra cada ejecución sensible (crear lead, tarea, cambios de configuración). |
| `IActivity`/notificaciones (`INotificationService`) | Aviso interno de nuevo prospecto o transferencia a humano. |
| `IEmailQueue` | Correos de seguimiento (solo cuando exista envío autorizado). |
| Patrón `BackgroundService` + `Channel` | Procesamiento del outbox de WhatsApp y tareas de IA. |
| SSE de notificaciones | Patrón reutilizado para el streaming del chat. |
| `IAppSettingsService` | Modelo, límites, textos de prompts administrables desde la UI. |
| `StoredFile` | PDF/XML de facturas no aplica; sí para documentos de conocimiento (PDF) si se decide. |

## 6. Decisiones abiertas

Ver `reports/fase-0-auditoria.md` sección "Decisiones que necesitan aprobación" y los ADR
de esta carpeta.
