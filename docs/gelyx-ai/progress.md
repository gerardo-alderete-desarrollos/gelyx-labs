# Progreso de Gelyx AI

Actualizar al finalizar cada fase.

| Fase | Estado | Fecha | Evidencia |
|---|---|---|---|
| 0 · Auditoría, documentación y arquitectura | ✅ Completada | 2026-12-17 | [reports/fase-0-auditoria.md](reports/fase-0-auditoria.md) |
| 1 · Core y persistencia | ✅ Desplegada en producción (PR #26) | 2026-12-17 | [reports/fase-1-core.md](reports/fase-1-core.md) |
| 2 · Agente comercial web | ⏳ Pendiente | — | — |
| 3 · WhatsApp | ⏳ Pendiente | — | — |
| 4 · Asistente administrativo | ⏳ Pendiente | — | — |
| 5 · Panel, seguridad y producción | ⏳ Pendiente | — | — |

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
- Proveedor de IA en producción: gateway gratuito sin API key (Pollinations) configurado por
  variables de entorno `Ai__OpenAi__BaseUrl` y `Ai__OpenAi__Model`; ese gateway no soporta function
  calling, por lo que para probar tools se requiere una API key gratuita (OpenRouter/Gemini) o
  deshabilitar las herramientas del agente desde la UI.
- Verificado en la base de producción (solo lectura): 10 tablas de IA, workspace `gelyx-labs`,
  2 agentes sembrados y tool `get_service_catalog` asignada; endpoints `gelyx-ai` responden 401
  sin sesión y la página web redirige a login.

