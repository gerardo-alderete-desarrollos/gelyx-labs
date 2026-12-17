# ADR-0001 · Gelyx AI como módulo del monolito existente (no microservicio)

- **Fecha**: 2026-12-17
- **Estado**: Propuesto (requiere aprobación)

## Contexto

Gelyx Labs ya opera una API .NET 10 con Clean Architecture, un web Next.js, autenticación
propia, auditoría, notificaciones, cola de correo y servicios en segundo plano. Gelyx AI
necesita reutilizar todo eso. La instrucción del proyecto exige no introducir
microservicios sin justificación.

## Decisión

Implementar Gelyx AI como módulo dentro de `GelyxLabs.Api` (carpetas `Features/GelyxAi` en
Application/Api, entidades en Domain, implementaciones en Infrastructure), con interfaces
propias que permitan extraerlo a futuro si el volumen lo exige.

## Consecuencias

- Positivas: reutiliza permisos, auditoría, SSE, outbox y despliegue; un solo deploy; menor
  costo operativo.
- Negativas: el ciclo de despliegue es compartido y hay que cuidar el acoplamiento.
- Mitigación: contratos `IAIProvider`, `IAgentOrchestrator`, `IAiToolRegistry` y
  `IConversationRepository`; sin dependencias de features de IA en Domain de otras áreas.
