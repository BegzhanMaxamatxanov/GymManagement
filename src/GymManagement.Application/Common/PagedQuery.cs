namespace GymManagementApi.Common;

/// <summary>A bounded page request. Out-of-range values are clamped instead of rejected.</summary>
public readonly record struct PagedQuery(int Page = 1, int PageSize = PagedQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 200;
    public const int MaxPageSize = 500;

    public int Take => PageSize <= 0 ? DefaultPageSize : Math.Min(PageSize, MaxPageSize);

    public int Skip => (Math.Clamp(Page, 1, 100_000) - 1) * Take;
}

/// <summary>One page of results together with the total number of matches.</summary>
public sealed record PagedList<T>(IReadOnlyList<T> Items, int Total)
{
    public PagedList<TOut> Map<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Total);
}
