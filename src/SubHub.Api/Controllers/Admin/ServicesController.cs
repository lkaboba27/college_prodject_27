using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/services"), Authorize(Policy = "Admin")]
public class ServicesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<List<ServiceDto>> All(string? search, int? categoryId)
    {
        var q = db.Services.Include(s => s.Category).Include(s => s.Plans).AsQueryable();
        if (categoryId is > 0) q = q.Where(s => s.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(s => EF.Functions.ILike(s.Name, $"%{search}%"));
        return (await q.OrderBy(s => s.Name).ToListAsync()).Select(s => s.ToDto(true, includeInactive: true)).ToList();
    }

    [HttpGet("categories")]
    public Task<List<CategoryDto>> Categories() => db.Categories.OrderBy(c => c.Name)
        .Select(c => new CategoryDto(c.CategoryId, c.Name)).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<ServiceDto>> Create(ServiceUpsert r)
    {
        var category = await db.Categories.FindAsync(r.CategoryId);
        if (category is null) return BadRequest(new { message = "Категория не найдена" });
        await using var tx = await db.Database.BeginTransactionAsync();
        var s = new Service { Category = category, Name = r.Name.Trim(), Description = r.Description, Color = r.Color, IsActive = r.IsActive };
        db.Services.Add(s);
        await db.SaveChangesAsync();
        Audit.Log(db, this.CurrentUserId(), "create", "service", s.ServiceId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return s.ToDto(true);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ServiceUpsert r)
    {
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        if (!await db.Categories.AnyAsync(c => c.CategoryId == r.CategoryId)) return BadRequest(new { message = "Категория не найдена" });
        (s.CategoryId, s.Name, s.Description, s.Color, s.IsActive) = (r.CategoryId, r.Name.Trim(), r.Description, r.Color, r.IsActive);
        Audit.Log(db, this.CurrentUserId(), "update", "service", id);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT service_id FROM services WHERE service_id = {id} FOR UPDATE");
        var s = await db.Services.FindAsync(id);
        if (s is null) return NotFound();
        var hasSubs = await db.Subscriptions.AnyAsync(x => x.Plan.ServiceId == id);
        if (hasSubs) { s.IsActive = false; }     // есть подписки — только скрываем
        else db.Services.Remove(s);                // иначе удаляем, тарифы каскадом
        Audit.Log(db, this.CurrentUserId(), hasSubs ? "deactivate" : "delete", "service", id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
}
