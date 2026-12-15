namespace GelyxLabs.Application;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int PageCount => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public static PagedResult<T> Of(IReadOnlyList<T> items, int total, int page, int pageSize) =>
        new(items, total, Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
