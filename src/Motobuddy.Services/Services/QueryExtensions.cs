using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

internal static class QueryExtensions
{
    public static IQueryable<MotorcycleRoute> VisibleTo(this IQueryable<MotorcycleRoute> routes, int riderId) =>
        routes.Where(route => !route.IsHidden && (route.Visibility == RouteVisibility.Public || route.AuthorId == riderId));

    public static async Task<PageResult<T>> ToPageAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToListAsync(ct);
        return new(items, total, page.Page, page.PageSize);
    }

    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 1555 or 2067 }
        || exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
