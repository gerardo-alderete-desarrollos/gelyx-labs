# ADR-0002 · Proveedor de IA desacoplado sobre OpenAI Responses API

- **Fecha**: 2026-12-17
- **Estado**: Propuesto

## Contexto

El proyecto exige `IAIProvider` desacoplado, OpenAI Responses API, modelo configurable y
la API key solo en backend. El backend ya integra proveedores externos con `HttpClient`
tipado (Mercado Pago, WhatsApp, Google Calendar, Resend) sin SDKs.

## Decisión

- `IAIProvider` en Application con DTOs propios (`AiRequest`, `AiResponse`, `AiToolCall`,
  `AiUsage`, `AiProviderError`).
- Implementación `OpenAiProvider` en Infrastructure usando `HttpClient` tipado contra
  `/v1/responses` (sin agregar el SDK oficial como dependencia en esta fase).
- Modelo y parámetros por opciones/`AgentConfig`; clave en `OPENAI_API_KEY`.

## Consecuencias

- Cambiar de proveedor o de modelo no toca el orquestador ni las tools.
- Tests con un `FakeAiProvider` sin llamadas reales.
- Si más adelante se necesita streaming complejo o features nuevas del SDK, se evalúa
  adoptarlo con un ADR nuevo.
