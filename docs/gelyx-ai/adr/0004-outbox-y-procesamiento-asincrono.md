# ADR-0004 · Outbox y procesamiento en segundo plano para webhooks e IA

- **Fecha**: 2026-12-17
- **Estado**: Propuesto

## Contexto

WhatsApp reintenta webhooks y exige respuestas rápidas; el procesamiento de IA es lento y
caro. El proyecto ya usa `BackgroundService` + `Channel` (EmailQueueService, recordatorios
de reuniones e insumos), y no tiene un patrón outbox persistente.

## Decisión

- El webhook de WhatsApp solo valida firma, deduplica (`WebhookEvent`) y escribe
  `OutboxMessage` en la misma transacción; responde 200 de inmediato.
- Un `BackgroundService` (polling con `FOR UPDATE SKIP LOCKED` sobre la tabla outbox)
  procesa los mensajes con reintentos, backoff y estado (`pending/processing/done/failed`).
- Los mensajes salientes de WhatsApp también pasan por el outbox (entrega confiable,
  reintentos, estados).
- El chat web puede procesar en la petición (streaming SSE) porque el usuario espera la
  respuesta en vivo; aun así registra la conversación y el uso.

## Consecuencias

- Procesamiento confiable aunque la API se reinicie.
- Una tabla más y un poller; complejidad acotada y reutilizable para otras tareas de IA.
- `FOR UPDATE SKIP LOCKED` funciona en PostgreSQL (Neon).
