using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class CategoryService(MotobuddyDbContext db)
{
    public async Task<IReadOnlyList<CategoryResponse>> ListAsync(bool includeInactive, CancellationToken ct) =>
        await db.Categories.AsNoTracking()
            .Where(x => includeInactive || x.IsActive)
            .OrderBy(x => x.Kind).ThenBy(x => x.Name)
            .Select(x => new CategoryResponse(x.Id, x.Kind, x.Name, x.IsActive))
            .ToListAsync(ct);

    public async Task<CategoryResponse> SaveAsync(int? id, CategoryRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        var category = id is int key
            ? await db.Categories.FindAsync([key], ct) ?? throw ServiceException.Missing("Category not found.")
            : new Category { Kind = request.Kind, Name = name, NormalizedName = normalized };

        if (category.Kind != request.Kind)
            throw ServiceException.Invalid("An existing category must keep its type.");

        category.Name = name;
        category.NormalizedName = normalized;
        category.IsActive = request.IsActive;
        if (id is null)
            db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw ServiceException.Conflict("An active category of this type already has this name.");
        }

        return new(category.Id, category.Kind, category.Name, category.IsActive);
    }

    internal async Task ValidateRouteCategoriesAsync(RouteRequest request, MotorcycleRoute? existing, CancellationToken ct)
    {
        var ids = new[] { request.StyleId, request.SurfaceId, request.DifficultyId };
        var categories = await db.Categories.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (!Valid(request.StyleId, CategoryKind.RidingStyle, existing?.StyleId)
            || !Valid(request.SurfaceId, CategoryKind.Surface, existing?.SurfaceId)
            || !Valid(request.DifficultyId, CategoryKind.Difficulty, existing?.DifficultyId))
            throw ServiceException.Invalid("Select a valid riding style, surface and difficulty.");

        bool Valid(int id, CategoryKind kind, int? previousId) =>
            categories.Any(x => x.Id == id && x.Kind == kind && (x.IsActive || x.Id == previousId));
    }
}
