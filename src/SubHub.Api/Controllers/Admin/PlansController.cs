using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;
using Npgsql;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/plans"), Authorize(Policy = "Admin")]
public class PlansController(AppDbContext db) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PlanDto>> Create(PlanUpsert r)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT service_id FROM services WHERE service_id = {r.ServiceId} FOR SHARE");
        if (!await db.Services.AnyAsync(s => s.ServiceId == r.ServiceId)) return BadRequest(new { message = "Сервис не найден" });
        if (decimal.Round(r.Price, 2) != r.Price) return BadRequest(new { message = "Укажите цену с точностью до копеек" });
        var p = new Plan { ServiceId = r.ServiceId, Name = r.Name.Trim(), Price = r.Price, PeriodDays = r.PeriodDays,
                           Features = r.Features, IsPopular = r.IsPopular, IsActive = r.IsActive };
        db.Plans.Add(p);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict(new { message = "Тариф с таким названием уже существует" }); }
        Audit.Log(db, this.CurrentUserId(), "create", "plan", p.PlanId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return p.ToDto();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, PlanUpsert r)
    {
        var p = await db.Plans.FindAsync(id);
        if (p is null) return NotFound();
        if (p.ServiceId != r.ServiceId) return BadRequest(new { message = "Тариф принадлежит другому сервису" });
        if (decimal.Round(r.Price, 2) != r.Price) return BadRequest(new { message = "Укажите цену с точностью до копеек" });
        (p.Name, p.Price, p.PeriodDays, p.Features, p.IsPopular, p.IsActive) = (r.Name.Trim(), r.Price, r.PeriodDays, r.Features, r.IsPopular, r.IsActive);
        Audit.Log(db, this.CurrentUserId(), "update", "plan", id);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict(new { message = "Тариф с таким названием уже существует" }); }
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT plan_id FROM plans WHERE plan_id = {id} FOR UPDATE");
        var p = await db.Plans.FindAsync(id);
        if (p is null) return NotFound();
        var hasSubscriptions = await db.Subscriptions.AnyAsync(s => s.PlanId == id);
        if (hasSubscriptions) p.IsActive = false; else db.Plans.Remove(p);
        Audit.Log(db, this.CurrentUserId(), hasSubscriptions ? "deactivate" : "delete", "plan", id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
}
