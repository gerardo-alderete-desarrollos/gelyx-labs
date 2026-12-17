# Facturación (CFDI)

Módulo `billing` de la plataforma. Emite facturas CFDI por los pagos de clientes y administra
los datos fiscales del emisor y del receptor.

## Estado (2026-12-17)

- **Fase 1 implementada**: factura desde un comprobante verificado, retenciones automáticas
  (editables) para personas morales, cancelación con motivo SAT, descarga de XML, datos
  fiscales del emisor en Configuración y perfil fiscal del receptor por cliente.
- **PAC en modo sandbox**: el servicio `SandboxPacService` genera un XML con forma de
  CFDI 4.0 y un UUID de prueba (sin sello real). Al contratar un PAC se reemplaza la
  implementación de `IPacService` por el adaptador del proveedor.
- **Pendiente**: complemento de pago (PPD), notas de crédito, solicitud desde el portal del
  cliente y envío de la factura por correo.

## Flujo

1. Un pago en línea (Mercado Pago) o una transferencia con comprobante queda registrado.
2. El admin verifica el comprobante en **Proyectos de clientes**.
3. En el mismo panel, **Facturar** pide los datos fiscales del receptor y timbra.
4. La factura queda en la lista del proyecto y en el módulo **Facturación**
   (`/dashboard/billing`) con estado, UUID y XML descargable.

## Datos fiscales

- **Emisor**: Configuración → Facturación (`billing.rfc`, `billing.legalName`,
  `billing.taxRegime`, `billing.postalCode`, `billing.email`, `billing.series`).
  Las claves del CSD y contraseñas **nunca** se guardan en la base ni en el repo: van al PAC o
  a variables de entorno.
- **Receptor**: se captura la primera vez que se factura a un cliente y se reutiliza
  (`billing_profiles`, uno por lead).
- **Retenciones**: se aplican por defecto cuando el RFC del receptor es de persona moral
  (12 caracteres): ISR 1.25% e IVA 10.6667% (dos tercios del IVA trasladado), sobre el
  subtotal. El admin puede ajustar los montos al facturar.

## Modelo

```
Invoice (invoices): folio único por serie, UUID, receptor (snapshot), totales, XML, estado
BillingProfile (billing_profiles): datos fiscales por lead (único)
PaymentReceipt 1─1 Invoice (índice único parcial por payment_receipt_id)
```

Estados de la factura: `draft`, `stamped`, `cancelled`, `error`.

## PAC

`IPacService` (Application) con `StampAsync(CfdiDocument)` y `CancelAsync(uuid, motivo)`.
- Sandbox: `SandboxPacService` (Infrastructure).
- Producción: adaptador del PAC contratado (pendiente de cuenta). Recomendación: PAC con
  pago por timbre y sin mensualidad.

## Seguridad

- Los datos fiscales del receptor los administra el admin (el portal del cliente queda para
  una siguiente entrega).
- Todo timbrado/cancelación se audita (`invoice.stamped`, `invoice.cancelled`).
- No se registran certificados, llaves ni contraseñas.
