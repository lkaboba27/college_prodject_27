using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/subscriptions"), Authorize(Policy = "Admin")]
public class SubscriptionsAdminController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SubscriptionDto>>> All(string? status, int? serviceId, string? search,
                                                        int page = 1, int pageSize = 25)
    {
        if (page < 1 || pageSize is < 1 or > 250 || ((long)page - 1) * pageSize > int.MaxValue)
            return BadRequest(new { message = "Некорректная пагинация" });
        var q = db.Subscriptions.Include(s => s.User).Include(s => s.Plan).ThenInclude(p => p.Service).AsQueryable();
        if (!string.IsNullOrEmpty(status))
        {
            if (!TryStatus(status, out var st)) return BadRequest(new { message = "Некорректный статус" });
            q = q.Where(s => s.Status == st);
        }
        if (serviceId is > 0) q = q.Where(s => s.Plan.ServiceId == serviceId);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(s => EF.Functions.ILike(s.User.Email, $"%{search}%") || EF.Functions.ILike(s.User.FullName, $"%{search}%")
                          || EF.Functions.ILike(s.Plan.Service.Name, $"%{search}%"));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(s => s.SubscriptionId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<SubscriptionDto>(items.Select(s => s.ToDto()).ToList(), total, page, pageSize);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] string status)
    {
        if (!TryStatus(status, out var target)) return BadRequest(new { message = "Некорректный статус" });
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT u.user_id FROM users u JOIN subscriptions s ON s.user_id = u.user_id
            WHERE s.subscription_id = {id} FOR UPDATE OF u
            """);
        var s = await db.Subscriptions.FromSqlInterpolated($"SELECT * FROM subscriptions WHERE subscription_id = {id} FOR UPDATE")
            .Include(x => x.User).SingleOrDefaultAsync();
        if (s is null) return NotFound();
        if (s.Status == target) return NoContent();
        if (s.Status is SubscriptionStatus.Expired or SubscriptionStatus.Cancelled)
            return Conflict(new { message = "Завершённую подписку можно оформить заново в веб-кабинете" });
        if (target == SubscriptionStatus.Active && (s.User.IsBlocked || s.EndDate <= BusinessTime.Today ||
            await db.Subscriptions.AnyAsync(x => x.UserId == s.UserId && x.PlanId == s.PlanId && x.Status == SubscriptionStatus.Active)))
            return Conflict(new { message = "Подписку нельзя активировать в текущем состоянии" });
        s.Status = target;
        s.PausedByBlock = false;
        if (target is SubscriptionStatus.Expired or SubscriptionStatus.Cancelled) s.AutoRenew = false;
        if (target == SubscriptionStatus.Cancelled) s.CancelledAt = DateTime.UtcNow;
        Audit.Log(db, this.CurrentUserId(), $"status:{target.ToString().ToLowerInvariant()}", "subscription", id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    private static bool TryStatus(string status, out SubscriptionStatus value) =>
        Enum.TryParse(status, true, out value) && Enum.IsDefined(value) &&
        string.Equals(value.ToString(), status, StringComparison.OrdinalIgnoreCase);
}
