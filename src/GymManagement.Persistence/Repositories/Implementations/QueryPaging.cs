using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

internal static class QueryPaging
{
    public static async Task<PagedList<T>> ToPagedListAsync<T>(this IQueryable<T> query, PagedQuery page)
    {
        var total = await query.CountAsync();
        var items = await query.Skip(page.Skip).Take(page.Take).ToListAsync();
        return new PagedList<T>(items, total);
    }
}
