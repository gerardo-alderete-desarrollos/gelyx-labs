# ADR-0005 · Tools como servicios de aplicación autorizados (allowlist)

- **Fecha**: 2026-12-17
- **Estado**: Propuesto

## Contexto

El modelo no debe tener acceso directo a base de datos ni ejecutar acciones arbitrarias.
Las tools son la única vía de acción del agente sobre el negocio.

## Decisión

- `IAiToolRegistry` mantiene una **allowlist cerrada** de tools implementadas en
  Application, cada una con: nombre, descripción, JSON Schema de argumentos, permiso
  requerido, límite por conversación y si requiere confirmación humana.
- La ejecución valida esquema y permiso del actor en el servidor (el modelo no otorga
  permisos), aplica límites e idempotencia, y registra `ToolExecution` y auditoría.
- Las tools reutilizan handlers/servicios existentes (p. ej. `CreateLeadCommand`) para no
  duplicar reglas de negocio.
- Sin SQL libre, sin HTTP arbitrario y sin acceso a archivos desde tools.

## Consecuencias

- El comportamiento del agente es predecible y auditable.
- Agregar capacidades exige código revisado, no solo instrucciones al modelo.
- Costo: cada tool nueva requiere implementación y pruebas.
