using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers;

[ApiController, Route("api")]
public class CatalogController(AppDbContext db) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<List<CategoryDto>> Categories() =>
        await db.Categories.OrderBy(c => c.Name).Select(c => new CategoryDto(c.CategoryId, c.Name)).ToListAsync();

    [HttpGet("services")]
    public async Task<List<ServiceDto>> Services(int? categoryId, string? search, string sort = "name")
    {
        var q = db.Services.Include(s => s.Category).Include(s => s.Plans).Where(s => s.IsActive);
        if (categoryId is > 0) q = q.Where(s => s.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            q = q.Where(s => EF.Functions.ILike(s.Name, pattern, "\\"));
        }
        var list = (await q.ToListAsync()).Select(s => s.ToDto(false));
        return (sort == "price" ? list.OrderBy(s => s.MinPrice).ThenBy(s => s.Name) : list.OrderBy(s => s.Name)).ToList();
    }

    [HttpGet("services/{id:int}")]
    public async Task<ActionResult<ServiceDto>> Service(int id)
    {
        var s = await db.Services.Include(x => x.Category).Include(x => x.Plans)
                                 .SingleOrDefaultAsync(x => x.ServiceId == id && x.IsActive);
        return s is null ? NotFound() : s.ToDto(true);
    }
}
