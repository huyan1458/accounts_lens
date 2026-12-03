namespace AccountsLens.Application.Persistence.Repositories;

/// <summary>
/// 分页查询结果。Page 和 PageSize 从 1 开始；TotalPages 由 TotalCount 与 PageSize 推导，
/// 无数据时为 0。
/// </summary>
public sealed class PagedResult<T>(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
{
    public IReadOnlyList<T> Items { get; } = items;

    public int Page { get; } = page;

    public int PageSize { get; } = pageSize;

    public int TotalCount { get; } = totalCount;

    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => Page < TotalPages;
}
