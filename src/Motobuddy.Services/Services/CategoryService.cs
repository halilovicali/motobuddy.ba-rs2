using Microsoft.EntityFrameworkCore;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Services;

public sealed class CategoryService(MotobuddyDbContext db)
{
    public Task<PageResult<CategoryResponse>> ListAsync(bool includeInactive, SearchPage page, CancellationToken ct) => db.Categories.AsNoTracking()
            .Where(x => (includeInactive || x.IsActive) && (page.Search == null || x.Name.Contains(page.Search)))
            .OrderBy(x => x.Kind).ThenBy(x => x.Name)
            .Select(x => new CategoryResponse(x.Id, x.Kind, x.Name, x.IsActive))
            .ToPageAsync(page, ct);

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

    public async Task EnsureReferenceDataAsync(CancellationToken ct)
    {
        string[] names = ["Sarajevo", "Herzegovina", "Central Bosnia", "Una-Sana", "Tuzla", "Posavina", "Banja Luka", "Eastern Bosnia"];
        string[] topics = ["General", "Technical issue", "Account", "Route or ride", "Other"];
        var existing = await db.Categories.AsNoTracking()
            .Where(x => x.Kind == CategoryKind.Region || x.Kind == CategoryKind.SupportTopic)
            .Select(x => new { x.Kind, x.NormalizedName }).ToListAsync(ct);
        foreach (var (kind, values) in new[] { (CategoryKind.Region, names), (CategoryKind.SupportTopic, topics) })
        {
            foreach (var name in values)
            {
                var normalized = name.ToUpperInvariant();
                if (!existing.Any(x => x.Kind == kind && x.NormalizedName == normalized))
                    db.Categories.Add(new Category { Kind = kind, Name = name, NormalizedName = normalized });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    internal async Task<string> ValidateRouteCategoriesAsync(RouteRequest request, MotorcycleRoute? existing, CancellationToken ct)
    {
        var ids = new[] { request.StyleId, request.SurfaceId, request.DifficultyId, request.RegionId };
        var categories = await db.Categories.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (!Valid(request.StyleId, CategoryKind.RidingStyle, existing?.StyleId)
            || !Valid(request.SurfaceId, CategoryKind.Surface, existing?.SurfaceId)
            || !Valid(request.DifficultyId, CategoryKind.Difficulty, existing?.DifficultyId)
            || !Valid(request.RegionId, CategoryKind.Region, existing?.RegionId))
            throw ServiceException.Invalid("Select a valid region, riding style, surface and difficulty.");
        return categories.Single(x => x.Id == request.RegionId).Name;

        bool Valid(int id, CategoryKind kind, int? previousId) =>
            categories.Any(x => x.Id == id && x.Kind == kind && (x.IsActive || x.Id == previousId));
    }
}
