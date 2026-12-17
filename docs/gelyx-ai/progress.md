# Progreso de Gelyx AI

Actualizar al finalizar cada fase.

| Fase | Estado | Fecha | Evidencia |
|---|---|---|---|
| 0 · Auditoría, documentación y arquitectura | ✅ Completada | 2026-12-17 | [reports/fase-0-auditoria.md](reports/fase-0-auditoria.md) |
| 1 · Core y persistencia | ✅ Implementada (PR pendiente de merge) | 2026-12-17 | [reports/fase-1-core.md](reports/fase-1-core.md) |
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
| pgvector | Se valida en la Fase 1; no bloquea el diseño. |
