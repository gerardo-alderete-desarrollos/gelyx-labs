# Gelyx AI

Gelyx AI es la línea de inteligencia artificial de Gelyx Labs dentro de la plataforma
principal: agentes conversacionales (comercial y administrativo) sobre los canales de chat
web y WhatsApp, con herramientas autorizadas sobre los datos del negocio.

Esta carpeta concentra la documentación de arquitectura, el modelo de dominio, seguridad,
integraciones, roadmap y despliegue del módulo.

## Índice

| Documento | Contenido |
|---|---|
| [architecture.md](architecture.md) | Arquitectura del módulo dentro de la API/web existentes |
| [domain-model.md](domain-model.md) | Entidades, relaciones, estados e índices |
| [security.md](security.md) | Autenticación, autorización, prompt injection, secretos, límites |
| [integrations.md](integrations.md) | OpenAI Responses API, WhatsApp Cloud API y servicios internos |
| [roadmap.md](roadmap.md) | Fases 0 a 5 con criterios de salida |
| [deployment.md](deployment.md) | Variables de entorno, infraestructura y migraciones |
| [progress.md](progress.md) | Progreso general por fase |
| [adr/](adr/) | Decisiones de arquitectura |
| [reports/](reports/) | Reportes por fase |

## Estado

- **Fase 0 (auditoría y arquitectura)**: completada el 2026-12-17. Sin código de
  funcionalidad ni migraciones. Ver [reports/fase-0-auditoria.md](reports/fase-0-auditoria.md).
- Las fases 1 a 5 esperan aprobación de las decisiones listadas en el reporte de la Fase 0.

## Regla de trabajo

Desarrollo incremental por fases: no se avanza de fase sin la instrucción del responsable
del proyecto. Cada fase deja reporte, pruebas y actualización de `progress.md`.
