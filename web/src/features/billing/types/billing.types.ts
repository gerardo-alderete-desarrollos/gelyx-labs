export type Invoice = {
  id: string;
  clientProjectId: string;
  paymentReceiptId: string | null;
  status: string;
  type: string;
  series: string;
  folio: number;
  uuid: string | null;
  receiverRfc: string;
  receiverName: string;
  cfdiUse: string;
  paymentForm: string;
  subtotal: number;
  tax: number;
  retentionIsr: number;
  retentionIva: number;
  total: number;
  pacName: string | null;
  createdAt: string;
  stampedAt: string | null;
  cancelledAt: string | null;
};

export type InvoiceDetail = {
  invoice: Invoice;
  itemsJson: string;
  conditions: string | null;
  cancelReason: string | null;
  xmlContent: string | null;
  errorCode: string | null;
};

export type BillingProfile = {
  rfc: string;
  legalName: string;
  taxRegime: string;
  postalCode: string;
  cfdiUse: string;
  email: string;
};

export type ReceiverInput = BillingProfile;

export type CreateInvoiceInput = {
  receiptId: string;
  receiver: ReceiverInput;
  paymentForm?: string | null;
  retentionIsr?: number | null;
  retentionIva?: number | null;
  concept?: string | null;
};
