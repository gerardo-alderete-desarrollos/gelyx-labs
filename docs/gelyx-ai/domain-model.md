# Modelo de dominio de Gelyx AI

Convenciones del proyecto: `Guid Id` generado en la entidad, `DateTimeOffset` en UTC,
EF Core con convención snake_case, estados como `string` documentados, eliminación lógica
solo donde aporte (conversaciones y conocimiento archivables).

Las entidades marcadas **existentes** ya viven en `GelyxLabs.Domain`; Gelyx AI las
reutiliza en lugar de duplicarlas.

## 1. Diagrama

```
Workspace 1─N ChannelConnection
Workspace 1─N AgentConfig 1─N AgentVersion
AgentConfig 1─N AgentTool

Workspace 1─N Conversation 1─N Message
Conversation 1─N ToolExecution
Conversation 1─N AIUsageRecord

ChannelConnection 1─N Conversation
Lead (existentes) 1─N Conversation
Lead 1─N LeadActivity (existentes)
Lead 1─N FollowUpTask

Workspace 1─N KnowledgeDocument 1─N KnowledgeChunk

WebhookEvent  ──(dedupe)──▶ OutboxMessage ──▶ procesamiento
```

## 2. Entidades

### Workspace

Espacio de trabajo multi-tenant. En la primera versión se siembra uno único.
- `Id`, `Slug` (`gelyx-labs`, único), `Name`, `IsActive`, `CreatedAt`, `SettingsJson?`
- Índice único por `Slug`.

### AgentConfig

Configuración vigente de un agente (`commercial` | `admin-assistant`).
- `Id`, `WorkspaceId`, `Key` (`commercial`, `admin-assistant`), `Name`,
  `SystemPrompt`, `Model?` (nulo = modelo por defecto), `Temperature?`,
  `MaxToolIterations`, `IsActive`, `CreatedAt`, `UpdatedAt`
- Único por (`WorkspaceId`, `Key`).

### AgentVersion

Historial inmutable de instrucciones/publicaciones.
- `Id`, `AgentConfigId`, `Version` (int), `SystemPrompt`, `PublishedAt`, `PublishedByUserId?`
- Único por (`AgentConfigId`, `Version`).

### AgentTool

Tools habilitadas por agente con sus límites.
- `Id`, `AgentConfigId`, `ToolKey` (`get_service_catalog`, `create_lead`, …),
  `IsEnabled`, `RequiresConfirmation`, `MaxCallsPerConversation`, `ConfigJson?`

### ChannelConnection

Conexión con un canal (WhatsApp, web).
- `Id`, `WorkspaceId`, `Kind` (`whatsapp`, `web`), `DisplayName`, `ExternalId?`
  (Phone Number ID), `Status` (`connected`, `disabled`, `error`), `SettingsJson?`,
  `CreatedAt`
- Los tokens **no** se guardan aquí: viven en variables de entorno.

### Conversation

Hilo de conversación por canal y actor.
- `Id`, `WorkspaceId`, `AgentConfigId`, `ChannelConnectionId?`, `Channel` (`web`, `whatsapp`, `admin`),
  `LeadId?` (cliente/prospecto existente), `ExternalContactId?` (teléfono normalizado o
  anónimo web), `Status` (`active`, `waiting_human`, `closed`), `Summary` (resumen IA),
  `StartedAt`, `LastMessageAt`, `ClosedAt?`, `IsArchived`
- Índices: (`WorkspaceId`, `LastMessageAt`), (`LeadId`), (`ExternalContactId`).

### Message

Mensaje individual.
- `Id`, `ConversationId`, `Role` (`user`, `assistant`, `system`, `tool`), `Content`
  (texto), `ToolName?`, `ToolPayloadJson?` (redactado), `ProviderMessageId?` (id de
  WhatsApp para dedupe), `InputTokens?`, `OutputTokens?`, `CreatedAt`
- Índices: (`ConversationId`, `CreatedAt`), único parcial por `ProviderMessageId`.

### FollowUpTask

Tarea comercial creada por el asistente administrativo.
- `Id`, `WorkspaceId`, `LeadId?`, `Title`, `Notes?`, `Status` (`open`, `done`, `cancelled`),
  `DueAt?`, `CreatedByUserId?`, `CreatedAt`, `CompletedAt?`

### KnowledgeDocument

Documento de conocimiento administrable (servicios, precios, FAQ, políticas).
- `Id`, `WorkspaceId`, `Title`, `Source` (`manual`, `file`), `MimeType?`,
  `StoredFileId?`, `Status` (`active`, `archived`, `processing`, `error`), `Version`,
  `CreatedAt`, `UpdatedAt`

### KnowledgeChunk

Fragmento indexado para recuperación.
- `Id`, `KnowledgeDocumentId`, `ChunkIndex`, `Content`, `TokenCount?`, `Embedding`
  (`vector(N)`, solo si pgvector está disponible), `CreatedAt`
- Índice por `KnowledgeDocumentId`; índice vectorial/IVFFlat o HNSW cuando aplique.

### AIUsageRecord

Consumo medible por solicitud.
- `Id`, `WorkspaceId`, `ConversationId?`, `AgentConfigId?`, `Provider`, `Model`,
  `InputTokens`, `OutputTokens`, `DurationMs`, `EstimatedCostUsd`, `CreatedAt`
- Índices: (`WorkspaceId`, `CreatedAt`).

### ToolExecution

Auditoría de cada tool invocada.
- `Id`, `ConversationId`, `ToolKey`, `ArgumentsJson` (redactado), `ResultJson?`,
  `Status` (`success`, `error`, `denied`, `timeout`), `ErrorCode?`, `DurationMs`,
  `CreatedAt`
- Índice (`ConversationId`, `CreatedAt`).

### WebhookEvent

Eventos externos deduplicados.
- `Id`, `Provider` (`whatsapp`), `ExternalEventId` (único), `PayloadJson`, `ReceivedAt`,
  `Status` (`queued`, `processed`, `failed`, `ignored`), `ProcessedAt?`, `Attempts`
- Único por (`Provider`, `ExternalEventId`).

### OutboxMessage

Cola transaccional de trabajo asíncrono.
- `Id`, `Type` (`whatsapp.inbound`, `whatsapp.outbound`, `ai.agent-run`, …),
  `PayloadJson`, `Status` (`pending`, `processing`, `done`, `failed`), `Attempts`,
  `AvailableAt`, `LockedAt?`, `LastError?`, `CreatedAt`, `ProcessedAt?`
- Índice para el poller: (`Status`, `AvailableAt`).

### Entidades existentes reutilizadas

- **Lead** y **LeadActivity**: ya existen en `Features/Leads`. El agente comercial crea
  leads a través del servicio existente (`CreateLeadCommand`) para no duplicar reglas.
- **AuditLog**: auditoría global.

## 3. Estados

| Entidad | Estados |
|---|---|
| `Conversation` | `active` → `waiting_human` → `closed` |
| `ChannelConnection` | `connected`, `disabled`, `error` |
| `KnowledgeDocument` | `active`, `archived`, `processing`, `error` |
| `WebhookEvent` | `queued` → `processed` / `ignored` / `failed` |
| `OutboxMessage` | `pending` → `processing` → `done` / `failed` (reintentos) |
| `FollowUpTask` | `open` → `done` / `cancelled` |

## 4. Aislamiento por workspace

Toda consulta de IA filtra por `WorkspaceId` resuelto en el servidor
(`IWorkspaceContext`), nunca enviado por el cliente. Los repositorios reciben el id de un
servicio de contexto y los tests cubren que no se pueda leer información de otro
workspace.

## 5. Notas de migración

- Sin migraciones en la Fase 0.
- En la Fase 1 se agregarán las entidades al `AppDbContext` con sus configuraciones y una
  migración EF nueva (`dotnet ef migrations add AddGelyxAi`).
- `vector(N)` solo si Neon permite `CREATE EXTENSION vector` en la base del proyecto
  (decisión pendiente, ver ADR-0003).
