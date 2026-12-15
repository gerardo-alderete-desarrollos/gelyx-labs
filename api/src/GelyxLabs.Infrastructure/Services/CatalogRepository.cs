namespace GelyxLabs.Infrastructure.Services;

using GelyxLabs.Application.Features.Catalog;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public sealed class CatalogRepository(AppDbContext context) : ICatalogRepository
{
    public async Task<IReadOnlyList<CatalogItemDto>> GetAllAsync(CancellationToken cancellationToken) =>
        await Query()
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.Name)
            .Select(item => new CatalogItemDto(item.Id, item.Kind, item.Key, item.Name, item.Price, item.IsActive, item.SortOrder))
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<CatalogItemDto>> GetActiveAsync(CancellationToken cancellationToken) =>
        await Query()
            .Where(item => item.IsActive)
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.Name)
            .Select(item => new CatalogItemDto(item.Id, item.Kind, item.Key, item.Name, item.Price, item.IsActive, item.SortOrder))
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyList<CatalogItemDto>> ReplaceAsync(IReadOnlyList<CatalogItemInput> items, CancellationToken cancellationToken)
    {
        var existing = await context.CatalogItems.ToListAsync(cancellationToken);
        var byKindAndKey = existing.ToDictionary(item => (item.Kind, item.Key));
        var kept = new HashSet<(string, string)>();

        foreach (var input in items)
        {
            if (byKindAndKey.TryGetValue((input.Kind, input.Key), out var item))
            {
                item.Name = input.Name;
                item.Price = input.Price;
                item.IsActive = input.IsActive;
                item.SortOrder = input.SortOrder;
            }
            else
            {
                context.CatalogItems.Add(new CatalogItem
                {
                    Kind = input.Kind,
                    Key = input.Key,
                    Name = input.Name,
                    Price = input.Price,
                    IsActive = input.IsActive,
                    SortOrder = input.SortOrder
                });
            }

            kept.Add((input.Kind, input.Key));
        }

        context.CatalogItems.RemoveRange(existing.Where(item => !kept.Contains((item.Kind, item.Key))));
        await context.SaveChangesAsync(cancellationToken);
        return await GetAllAsync(cancellationToken);
    }

    private IQueryable<CatalogItem> Query() => context.CatalogItems.AsNoTracking();
}
