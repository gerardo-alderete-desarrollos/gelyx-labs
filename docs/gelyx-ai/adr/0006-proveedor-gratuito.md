# ADR-0006 · Proveedor de IA sin costo mientras no haya cuenta de OpenAI

- **Fecha**: 2026-12-17
- **Estado**: Aprobado por el responsable del proyecto (sin cuenta de OpenAI todavía)

## Contexto

No hay cuenta ni presupuesto de OpenAI. Se necesita preparar todo para integrarla después
sin bloquear el desarrollo ni generar gasto ahora. El proveedor ya está desacoplado
(`IAIProvider`, ADR-0002).

## Decisión

- `IAIProvider` se implementa sobre una **API compatible con OpenAI** (chat completions):
  base URL, modelo y API key configurables por opciones.
- En desarrollo se usa **Ollama local** (`http://localhost:11434/v1`), gratuito y ya
  disponible en la máquina de desarrollo, o modelos **gratuitos de OpenRouter / Gemini free
  tier** (requieren una API key gratuita) para probar conversaciones reales en producción.
- En pruebas automatizadas se usa `FakeAiProvider` determinista (sin red ni costo).
- La integración con la **Responses API oficial de OpenAI** queda como adaptador adicional
  que se activa al contratar la cuenta; el modelo se cambia por configuración, no por código.

## Consecuencias

- Desarrollo y pruebas sin costo.
- Cuando haya presupuesto, solo se configura `AI__OPENAI__APIKEY`, el modelo y la base URL
  oficial: el orquestador y las tools no cambian.
- Los modelos gratuitos suelen tener límites de tasa y menor calidad: suficiente para
  desarrollo y demo, no para producción final.
