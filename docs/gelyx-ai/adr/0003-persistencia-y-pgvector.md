# ADR-0003 · Persistencia en PostgreSQL; pgvector solo si Neon lo permite

- **Fecha**: 2026-12-17
- **Estado**: Propuesto (validación pendiente)

## Contexto

El historial, la configuración y el conocimiento deben persistir en PostgreSQL (Neon). El
RAG puede usar embeddings vectoriales, pero no se debe introducir una base vectorial
externa ni infraestructura adicional sin justificación.

## Decisión

- Todo el modelo de Gelyx AI en PostgreSQL con EF Core.
- Para recuperación de conocimiento:
  - Si Neon permite `CREATE EXTENSION IF NOT EXISTS vector;` → columna `vector(N)` y
    búsqueda por similitud con índice HNSW/IVFFlat en la propia base.
  - Si no → recuperación por texto completo (`tsvector`, español) en la primera versión,
    sin embeddings.
- La decisión se valida en la Fase 1 contra la base real del proyecto, no antes.

## Consecuencias

- Sin servicios extra ni costos nuevos.
- Si se usa full-text, la calidad del RAG será menor pero suficiente para un catálogo
  pequeño (servicios, precios, FAQ).
- El campo `Embedding` queda nullable para migrar después sin romper datos.
