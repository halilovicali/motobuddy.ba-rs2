using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Motobuddy.Model;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;
using Motobuddy.Services.Services;

namespace Motobuddy.WebAPI.Controllers;

[Route("api/categories")]
public sealed class CategoriesController(CategoryService categories) : RiderControllerBase
{
    [HttpGet]
    public Task<PageResult<CategoryResponse>> List([FromQuery] SearchPage page, CancellationToken ct) => categories.ListAsync(false, page, ct);

    [Authorize(Roles = nameof(UserRole.Administrator)), HttpGet("admin")]
    public Task<PageResult<CategoryResponse>> AdminList([FromQuery] SearchPage page, CancellationToken ct) => categories.ListAsync(true, page, ct);

    [Authorize(Roles = nameof(UserRole.Administrator)), HttpPost]
    public async Task<ActionResult<CategoryResponse>> Create(CategoryRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await categories.SaveAsync(null, request, ct));

    [Authorize(Roles = nameof(UserRole.Administrator)), HttpPut("{id:int}")]
    public Task<CategoryResponse> Update(int id, CategoryRequest request, CancellationToken ct) =>
        categories.SaveAsync(id, request, ct);
}
