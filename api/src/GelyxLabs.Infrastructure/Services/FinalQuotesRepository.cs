namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class FinalQuotesRepository : IFinalQuotesRepository
{
    private readonly AppDbContext _context;

    public FinalQuotesRepository(AppDbContext context) => _context = context;

    public Task<ClientProject?> FindProjectAsync(Guid id, CancellationToken cancellationToken) =>
        _context.ClientProjects.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Lead?> FindLeadAsync(Guid id, CancellationToken cancellationToken) =>
        _context.Leads.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task AddFinalQuoteAsync(FinalQuote quote, CancellationToken cancellationToken) =>
        await _context.FinalQuotes.AddAsync(quote, cancellationToken);

    public Task<FinalQuote?> FindFinalQuoteAsync(Guid id, CancellationToken cancellationToken) =>
        _context.FinalQuotes.SingleOrDefaultAsync(q => q.Id == id, cancellationToken);

    public Task<FinalQuote?> FindFinalQuoteByTokenAsync(string token, CancellationToken cancellationToken) =>
        _context.FinalQuotes.SingleOrDefaultAsync(q => q.Token == token, cancellationToken);

    public async Task<IReadOnlyList<FinalQuote>> GetFinalQuotesAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _context.FinalQuotes.Where(q => q.ClientProjectId == projectId).OrderByDescending(q => q.Version).ToListAsync(cancellationToken);

    public async Task AddSignatureAsync(QuoteSignature signature, CancellationToken cancellationToken) =>
        await _context.QuoteSignatures.AddAsync(signature, cancellationToken);

    public async Task<IReadOnlyList<QuoteSignature>> GetSignaturesAsync(Guid quoteId, CancellationToken cancellationToken) =>
        await _context.QuoteSignatures.AsNoTracking().Where(s => s.FinalQuoteId == quoteId).OrderBy(s => s.SignedAt).ToListAsync(cancellationToken);

    public Task<QuoteSignature?> FindSignatureAsync(Guid id, CancellationToken cancellationToken) =>
        _context.QuoteSignatures.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task AddReceiptAsync(PaymentReceipt receipt, CancellationToken cancellationToken) =>
        await _context.PaymentReceipts.AddAsync(receipt, cancellationToken);

    public Task<PaymentReceipt?> FindReceiptAsync(Guid id, CancellationToken cancellationToken) =>
        _context.PaymentReceipts.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PaymentReceipt>> GetReceiptsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _context.PaymentReceipts.AsNoTracking().Where(r => r.ClientProjectId == projectId).OrderByDescending(r => r.ReceivedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentMilestone>> GetMilestonesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        // Only the active plan: milestones from superseded quote versions stay as history.
        var activeQuoteIds = _context.FinalQuotes
            .Where(q => q.ClientProjectId == projectId && q.Status != FinalQuoteStatuses.Superseded)
            .Select(q => q.Id);
        return await _context.PaymentMilestones.AsNoTracking()
            .Where(m => m.ClientProjectId == projectId && (m.FinalQuoteId == null || activeQuoteIds.Contains(m.FinalQuoteId.Value)))
            .OrderBy(m => m.SortOrder).ThenBy(m => m.DueAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentMilestone>> GetMilestonesForUpdateAsync(Guid projectId, CancellationToken cancellationToken) =>
        await _context.PaymentMilestones.Where(m => m.ClientProjectId == projectId).OrderBy(m => m.SortOrder).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentMilestone>> GetMilestonesDueAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await _context.PaymentMilestones
            .Where(m => m.DueAt != null && m.DueAt <= now && (m.Status == "pending" || m.Status == "due" || m.Status == "overdue"))
            .OrderBy(m => m.DueAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentMilestone>> GetMilestonesByQuoteAsync(Guid quoteId, CancellationToken cancellationToken) =>
        await _context.PaymentMilestones.AsNoTracking().Where(m => m.FinalQuoteId == quoteId).OrderBy(m => m.SortOrder).ThenBy(m => m.DueAt).ToListAsync(cancellationToken);

    public Task<PaymentMilestone?> FindMilestoneAsync(Guid id, CancellationToken cancellationToken) =>
        _context.PaymentMilestones.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task AddMilestonesAsync(IEnumerable<PaymentMilestone> milestones, CancellationToken cancellationToken) =>
        await _context.PaymentMilestones.AddRangeAsync(milestones, cancellationToken);

    public Task RemoveMilestonesAsync(IEnumerable<PaymentMilestone> milestones, CancellationToken cancellationToken)
    {
        _context.PaymentMilestones.RemoveRange(milestones);
        return Task.CompletedTask;
    }

    public async Task<string> NextQuoteFolioAsync(CancellationToken cancellationToken)
    {
        var number = await _context.Database
            .SqlQueryRaw<int>("SELECT nextval('final_quote_folio_seq') AS \"Value\"")
            .SingleAsync(cancellationToken);
        return $"GLX-C-{DateTimeOffset.UtcNow.Year}-{number:0000}";
    }

    public async Task<IReadOnlyList<FinalQuote>> GetSignedQuotesWithPendingReceiptAsync(CancellationToken cancellationToken) =>
        await _context.FinalQuotes
            .Where(q => q.Status == "signed_both" && q.ReceiptReminderCount < 2)
            .OrderBy(q => q.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _context.SaveChangesAsync(cancellationToken);
}
