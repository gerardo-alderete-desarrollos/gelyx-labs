# Plan de pagos por proyecto

Diseño acordado (2026-12-15). Implementado por fases.

## Estado

- **Fase 1 implementada (2026-12-15)**: hitos por proyecto generados desde la cotización final
  (plantilla de settings o plan personalizado), recibos ligados a hitos, progreso cobrado/pendiente,
  disparo de hitos al cambiar el estado del proyecto, vencidos y recordatorios por correo, y
  plantilla por defecto editable en Settings. El panel de la cotización final administra el plan;
  la página pública de firma y el portal del cliente muestran el plan y permiten registrar el
  comprobante por hito. El dashboard muestra facturado, cobrado, por cobrar y vencido, y al vencer
  un hito se envía recordatorio al cliente y notificación interna.
- **Fase 2 implementada (2026-12-16)**: link de pago por hito con Checkout Pro de Mercado Pago y
  webhook público de conciliación (valida firma, marca el hito pagado y registra el recibo). Las
  credenciales viven en variables de entorno (`MercadoPago__AccessToken`,
  `MercadoPago__WebhookSecret`), nunca en el repo ni en la base de datos.
- **Fase 3 (facturación CFDI, 2026-12-17)**: módulo `billing` con emisión de facturas por pago verificado,
  sandbox del PAC (sin cuenta todavía), retenciones automáticas para personas morales, cancelación con
  motivos SAT y descarga de XML. Ver `docs/BILLING.md`. Los recargos por vencimiento siguen pendientes.
- **Automatización del estado del proyecto (2026-12-16)**: el estado avanza solo con los eventos
  del proyecto (firma, insumos, pagos), el soporte expira a los 90 días de garantía y el admin y el
  portal muestran el avance como stepper.

## Automatización del estado del proyecto

Orden canónico: `quoted < accepted < intake < in_development < first_review < delivery < done < support < no_support`.
La automatización solo avanza; retroceder es override manual.

| Evento | Transición |
|---|---|
| Cotización final firmada por ambas partes | `quoted/accepted → intake` |
| Insumos aprobados **y** primer pago recibido | `accepted/intake → in_development` |
| Último hito pagado | `in_development/first_review → delivery` |
| Admin marca terminado | `→ done` (inicia la garantía de 90 días) |
| Garantía en curso | `done → support` |
| 90 días cumplidos sin plan de soporte | `support → no_support` |

- La tabla de pagos por defecto se ajustó a: 50% al entrar a `intake`, 30% en `in_development`,
  20% en `first_review` (así el último pago ocurre antes de la entrega).
- Cada transición automática se audita (`client_project.status_automated`) y dispara los hitos
  configurados para el nuevo estado.
- `first_review` y `done` siguen siendo acciones humanas asistidas desde la UI ("Enviar a
  revisión", "Marcar entrega", "Marcar terminado").

## Decisiones

- El plan de pagos es **por proyecto** y se define al generar la **cotización final**.
- Existe una **plantilla por defecto** en settings (base 50/30/20) que se aplica a todos los proyectos nuevos, editable desde el admin.
- Cada proyecto puede tener un plan **personalizado** si se acordó otro criterio; se captura manualmente en la cotización final.
- PSP elegido para pago en línea: **Mercado Pago** (tarjeta, SPEI, OXXO).
- La transferencia SPEI/depósito manual con comprobante se mantiene como método principal.
- **CFDI**: módulo de facturación implementado (2026-12-17) con datos fiscales del emisor en settings y del receptor por cliente; el timbrado real se conecta al contratar el PAC (hoy sandbox).

## Modelo de datos

```
ClientProject 1─N PaymentMilestone 1─N PaymentReceipt
Settings: payments.planTemplate (jsonb), payments.* bancarios (ya existen)
```

- `PaymentMilestone`: `Id`, `ClientProjectId`, `FinalQuoteId?`, `Concept`, `Percentage`, `Amount`, `TriggerType` (`status` | `date` | `manual`), `TriggerStatus?` (estado del proyecto), `DueAt?`, `Status` (`pending/due/submitted/paid/waived/overdue`), `PaidAt?`, `SortOrder`.
- `PaymentReceipt.MilestoneId` (nullable, retrocompatible).
- Validaciones: suma de hitos = total de la cotización final (IVA incluido); al menos un hito; 0 < porcentaje <= 100; no borrar hitos con recibos; permitir `waived` con motivo auditado.

## Disparadores (recomendación)

Ambos, con `TriggerType` por hito:
- `status`: se marca `due` al llegar el proyecto a un estado (50% en `intake`, 30% en `in_development`, 20% en `first_review` en la plantilla por defecto). Es el caso normal.
- `date`: fecha de vencimiento acordada, útil en planes personalizados.
- `manual`: el admin lo activa.

Al vencer sin pago: `overdue`, recordatorio al cliente y notificación interna.

## Dónde entra en el flujo

1. **Cotización final** (`final-quote-panel`): definir plan (plantilla o personalizado) y regenerar hitos.
2. **Firma del cliente** (`/firma/[token]`): muestra el plan antes de firmar.
3. **Portal del cliente** (`/portal`) y páginas públicas: saldo, hitos pendientes, subir comprobante por hito.
4. **Admin** (`/dashboard/client-projects`): cobrado vs pendiente, verificar/rechazar comprobantes, marcar pagado/condonado, ajustar plan con auditoría.
5. **Cambios de estado del proyecto**: disparan hitos `due` y recordatorios.
6. **Dashboard**: facturado, cobrado, pendiente, vencido.
7. **Settings**: plantilla por defecto; datos bancarios ya existentes.

## Mercado Pago (fase 2)

- Interfaz `IPaymentProvider` en Application para no quedar amarrados al PSP.
- `MercadoPagoPaymentProvider` en Infrastructure: crea preferencia por hito (monto, `external_reference = milestoneId`, back URLs, `notification_url`).
- Webhook público `POST /api/v1/public/payments/mercadopago` con validación de firma; concilia hito + recibo automáticamente.
- Credenciales en variables de entorno (no en el repo): `MercadoPago__AccessToken` y `MercadoPago__WebhookSecret`.
- Link de pago disponible en la firma pública, el portal del cliente y el panel admin (permiso `client-projects.update`).
- Con credenciales de prueba se usa `sandbox_init_point`; con producción, `init_point`.

## Fases

1. **Fase 1 (sin PSP)**: hitos + recibos por hito + progreso + recordatorios + planilla por defecto en settings.
2. **Fase 2**: link de pago Mercado Pago + webhook de conciliación.
3. **Fase 3**: CFDI/facturación y recargos por vencimiento.
