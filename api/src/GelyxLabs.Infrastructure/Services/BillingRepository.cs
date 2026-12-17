namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Billing;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class BillingRepository(AppDbContext context) : IBillingRepository
{
    public Task<BillingProfile?> FindProfileAsync(Guid leadId, CancellationToken cancellationToken) =>
        context.BillingProfiles.SingleOrDefaultAsync(profile => profile.LeadId == leadId, cancellationToken);

    public async Task AddProfileAsync(BillingProfile profile, CancellationToken cancellationToken) =>
        await context.BillingProfiles.AddAsync(profile, cancellationToken);

    public async Task<int> NextInvoiceFolioAsync(string series, CancellationToken cancellationToken)
    {
        var latest = await context.Invoices
            .Where(invoice => invoice.Series == series)
            .Select(invoice => (int?)invoice.Folio)
            .MaxAsync(cancellationToken);
        return (latest ?? 0) + 1;
    }

    public async Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken) =>
        await context.Invoices.AddAsync(invoice, cancellationToken);

    public Task<Invoice?> FindInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        context.Invoices.SingleOrDefaultAsync(invoice => invoice.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Invoice>> GetInvoicesAsync(Guid? clientProjectId, CancellationToken cancellationToken)
    {
        var query = context.Invoices.AsNoTracking();
        if (clientProjectId is { } projectId) query = query.Where(invoice => invoice.ClientProjectId == projectId);
        return await query.OrderByDescending(invoice => invoice.CreatedAt).Take(200).ToListAsync(cancellationToken);
    }

    public Task<bool> ReceiptHasInvoiceAsync(Guid receiptId, CancellationToken cancellationToken) =>
        context.Invoices.AnyAsync(invoice => invoice.PaymentReceiptId == receiptId, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
