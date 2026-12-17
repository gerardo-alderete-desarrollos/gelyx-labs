# Roadmap de Gelyx AI

Cada fase termina con reporte en `reports/`, pruebas verdes y `progress.md` actualizado.
Ninguna fase avanza sin instrucción del responsable.

## Fase 0 · Auditoría, documentación y arquitectura (completada 2026-12-17)

Entregables: auditoría del repositorio, arquitectura propuesta, modelo de dominio,
seguridad, integraciones, roadmap, despliegue, ADR y reporte con riesgos y decisiones
pendientes. **Sin código de funcionalidad ni migraciones.**

Criterio de salida: documentación revisada y decisiones aprobadas.

## Fase 1 · Gelyx AI Core y persistencia

- Entidades de dominio + `AppDbContext` + migración EF.
- `GelyxAiModule` con permisos; workspace único sembrado.
- `IAIProvider` (cliente Responses API) + `IAgentOrchestrator` + `IAiToolRegistry`.
- Persistencia de conversaciones, mensajes, uso y ejecuciones de tools.
- Endpoints base de administración (config de agente, conocimiento).
- Tests unitarios e integración con proveedor simulado.

Criterio de salida: una conversación de prueba se persiste y responde con el proveedor
simulado, sin secretos y con permisos validados.

## Fase 2 · Agente comercial (chat web)

- Widget flotante en la web pública con SSE, historial y aviso de privacidad.
- Tools: `get_service_catalog`, `recommend_service`, `create_lead`, `request_human_contact`.
- Catálogo y precios desde `CatalogItems` (fuente administrable), nunca hardcodeados.
- Notificación interna de nuevos prospectos.
- Rate limiting, límites de consumo y auditoría.

## Fase 3 · WhatsApp

- Webhook con verificación y firma, dedupe y outbox.
- Background service de procesamiento y envío.
- Ventana de 24 h, plantillas y estados de entrega.
- Configuración del canal desde el panel.

## Fase 4 · Asistente administrativo

- Chat del asistente en el dashboard (solo autenticados, permiso `gelyx-ai.use`).
- Tools: `search_leads`, `get_lead_details`, `summarize_conversation`,
  `get_pending_followups`, `create_followup_task`, `draft_followup_email`,
  `get_sales_metrics`.
- Confirmación humana para operaciones sensibles; borradores de correo sin envío.

## Fase 5 · Panel, seguridad y producción

- Panel de conversaciones, agentes, conocimiento y métricas de consumo/costo.
- Hardening de prompt injection, pruebas adversariales, auditoría completa.
- Observabilidad, alertas de costo/errores, runbook y despliegue autorizado.
- Documentación final y criterios de operación.

## Riesgos que pueden mover el roadmap

- Habilitación de WhatsApp en producción (requiere cuenta Meta verificada y revisión).
- Costo de embeddings/pgvector; puede posponerse el RAG vectorial.
- Aprobación de presupuesto de OpenAI.
