# Seguridad de Gelyx AI

## 1. Autenticación y autorización

- **Asistente administrativo y panel**: JWT existente + policies por permiso. El backend
  valida permisos en cada operación; la UI solo oculta.
- **Chat web público**: sesión anónima con cookie httpOnly firmada (sin datos personales),
  rate limit por IP y por sesión, y captcha/consentimiento si el abuso lo exige.
- **WhatsApp**: webhook público protegido por firma, no por JWT.

### Permisos propuestos (`GelyxAiModule`)

| Permiso | Descripción |
|---|---|
| `gelyx-ai.access` | Acceso al módulo en el menú |
| `gelyx-ai.read` | Ver conversaciones y configuración |
| `gelyx-ai.use` | Usar el asistente administrativo |
| `gelyx-ai.manage` | Editar agentes, tools y conocimiento |
| `gelyx-ai.chat` | Usar el chat público (rol anónimo vía policy interna) |

Los permisos se asignan a roles desde la matriz existente. En la primera versión:
Admin todo; Soporte `access/read/use`; Usuario `access/use` (asistente) si se decide.

## 2. Límites del modelo (lo que NO puede hacer)

- No tiene acceso a PostgreSQL ni a la red: solo invoca tools registradas.
- No puede concederse permisos: cada tool valida el permiso del actor en el servidor.
- No puede enviar correos: `draft_followup_email` solo genera el borrador.
- No puede modificar configuración comercial ni precios: son datos administrables por la UI.
- No puede ejecutar SQL libre, código arbitrario ni llamadas HTTP arbitrarias.

## 3. Prompt injection

- Contenido del usuario, documentos de conocimiento y mensajes de WhatsApp se tratan como
  **no confiables**: se delimitan y se etiquetan como datos, nunca como instrucciones.
- El system prompt del agente se arma en el servidor y no acepta sobrescrituras del usuario.
- Las reglas de tools son estructurales (allowlist + esquema + permisos), no dependen de
  que el modelo obedezca.
- Salida del modelo validada antes de usarse (tool arguments por JSON Schema).
- Pruebas adversariales en la Fase 5 con casos de inyección documentados.

## 4. Confirmación humana

Operaciones sensibles (crear tarea, modificar datos del lead, generar borradores a nombre de
un usuario) requieren confirmación explícita en la UI antes de ejecutarse. El modelo propone;
el usuario autenticado confirma.

## 5. Secretos y configuración

- API key de OpenAI, token de WhatsApp, app secret y verify token **solo** en variables de
  entorno del hosting; nunca en la base, el repo ni logs.
- `.env.example` documenta los nombres con valores vacíos.
- Los tokens de canal no se guardan en `ChannelConnection`.
- Rotación documentada en `deployment.md`.

## 6. Validación de entradas y webhooks

- WhatsApp: verificación del reto (`hub.mode`/`hub.verify_token`), validación de
  `X-Hub-Signature-256` (HMAC-SHA256 del cuerpo con el app secret) en tiempo constante,
  deduplicación por `messages[].id` y límite de tamaño del payload.
- Chat: límite de longitud de mensaje, rate limiting, rechazo de contenido binario.
- Todas las tools validan sus argumentos con FluentValidation/JSON Schema y reglas de negocio.

## 7. Rate limiting y consumo

Políticas nuevas en `Program.cs`:

| Policy | Uso | Límite sugerido |
|---|---|---|
| `ai-chat` | Chat web público | 10 mensajes/min por IP/sesión |
| `ai-assistant` | Asistente admin | 30 mensajes/min por usuario |
| `whatsapp-webhook` | Webhook de Meta | alto (Meta reintenta) + firma obligatoria |

Además: límite diario de tokens por workspace, máximo de iteraciones de tools por
solicitud (p. ej. 5), timeout por llamada al proveedor y circuit breaker ante errores
repetidos.

## 8. Datos personales

- Minimización: solo nombre, correo/teléfono y necesidad, con consentimiento antes de
  registrar el lead (el agente lo solicita).
- Retención de conversaciones: **12 meses** (aprobado 2026-12-17), luego anonimización.
- No se envían a OpenAI datos que no sean necesarios para la conversación.
- Los logs no incluyen mensajes completos ni secretos; audit log solo metadatos.

## 9. Auditoría

`IAuditLogger` registra: creación de leads, tareas, cambios de configuración de agentes y
conocimiento, transferencias a humano y confirmaciones del asistente. `ToolExecution` da
trazabilidad técnica de cada invocación (argumentos y resultado redactados).

## 10. Aislamiento por workspace

`IWorkspaceContext` resuelve el workspace desde el usuario autenticado o configuración
(el público web usa el workspace del deployment). Ningún endpoint acepta `workspaceId` del
cliente. Los repositorios filtran siempre por workspace y hay tests de aislamiento.
