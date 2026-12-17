# Progreso de Gelyx AI

Actualizar al finalizar cada fase.

| Fase | Estado | Fecha | Evidencia |
|---|---|---|---|
| 0 · Auditoría, documentación y arquitectura | ✅ Completada | 2026-12-17 | [reports/fase-0-auditoria.md](reports/fase-0-auditoria.md) |
| 1 · Core y persistencia | ✅ Desplegada en producción (PR #26) | 2026-12-17 | [reports/fase-1-core.md](reports/fase-1-core.md) |
| 2 · Agente comercial web | ✅ Desplegada en producción (PR #30) | 2026-12-17 | [reports/fase-2-commercial-web.md](reports/fase-2-commercial-web.md) |
| 3 · WhatsApp | ✅ Implementada (PR pendiente de merge) | 2026-12-17 | [reports/fase-3-whatsapp.md](reports/fase-3-whatsapp.md) |
| 4 · Asistente administrativo | ✅ Implementada (PR pendiente de merge) | 2026-12-17 | [reports/fase-4-admin-assistant.md](reports/fase-4-admin-assistant.md) |
| 5 · Panel, seguridad y producción | ✅ Implementada (PR pendiente de merge) | 2026-12-17 | [reports/fase-5-panel-security.md](reports/fase-5-panel-security.md) |

## Cierre de pendientes (2026-12-17)

- Confirmación humana por acción: implementada (acciones pendientes con botón Confirmar).
- Batería adversarial documentada: `GelyxAiSecurityTests` + tabla en `security.md`.
- Alerta de costo diario: `AiCostAlertService` con precios por millón configurables.
- Retención de 12 meses: servicio diario (`Ai:RetentionDays`).
- Pendiente bloqueado: WhatsApp Business (sin cuenta de Meta).

## Decisiones (2026-12-17)

| Tema | Decisión |
|---|---|
| OpenAI | Aún sin cuenta/presupuesto. Se prepara la integración y se opera con proveedor gratuito (Ollama local / OpenRouter free / Gemini free). Ver ADR-0006. |
| WhatsApp | Número dedicado: 56 6507 6883. Cuenta de WhatsApp Business (Meta) pendiente; sin ella el canal queda deshabilitado. |
| Modelo por defecto | Proveedor compatible OpenAI con modelo gratuito configurable; `FakeAiProvider` en tests. Sin costo hasta contratar OpenAI. |
| Retención de conversaciones | **Aprobada: 12 meses**, luego anonimización. |
| Alcance del RAG | **Aprobado**: full-text en PostgreSQL primero; pgvector solo si Neon lo permite y mejora la recuperación. Precios siempre desde datos estructurados. |
| pgvector | **Validado**: Neon ofrece pgvector 0.8.7 (`pg_available_extensions`); se habilita con `CREATE EXTENSION vector` cuando se implemente el RAG. |

## Despliegue Fase 1 (2026-12-17)

- API en Render (`gelyx-labs-api`) LIVE con la migración `AddGelyxAi` aplicada y el módulo `gelyx-ai`
  sincronizado (permisos asignados a Admin).
- Web en Vercel con la página `/dashboard/gelyx-ai` desplegada.
- Proveedor de IA en producción: **OpenRouter** con API key gratuita configurada en Render
  (`Ai__OpenAi__BaseUrl=https://openrouter.ai/api/v1`, `Ai__OpenAi__Model=z-ai/glm-5.3:free`,
  `Ai__OpenAi__ApiKey` en variables de entorno, nunca en el repo). Probado en producción:
  el agente comercial respondió con precios reales del catálogo invocando `get_service_catalog`
  y el asistente administrativo resumió correctamente. Los modelos gratuitos tienen límites de
  tasa intermitentes (429 `ai_provider_rate_limited`) que se muestran con un mensaje claro.
- Modelo en producción: `nvidia/nemotron-3.5-lightning:free` (gratuito, con tools). Probado el chat web público
  en producción: respondió con precios reales del catálogo usando `get_service_catalog` y `recommend_service`.
- Recordatorio operativo: el alias `gelyxs-labs.vercel.app` es manual y debe reasignarse tras cada despliegue
  (`vercel alias set <deployment> gelyxs-labs.vercel.app`).
- Verificado en la base de producción (solo lectura): 10 tablas de IA, workspace `gelyx-labs`,
  2 agentes sembrados y tool `get_service_catalog` asignada; endpoints `gelyx-ai` responden 401
  sin sesión y la página web redirige a login.

