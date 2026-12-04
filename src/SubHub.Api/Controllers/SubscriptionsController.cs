using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;
using Npgsql;

namespace SubHub.Api.Controllers;

[ApiController, Route("api")]
[Authorize(Policy = "Client")]
public class SubscriptionsController(AppDbContext db) : ControllerBase
{
    private IQueryable<Subscription> Full() => db.Subscriptions
        .Include(s => s.Plan).ThenInclude(p => p.Service).Include(s => s.User);

    [HttpGet("subscriptions/my")]
    public async Task<List<SubscriptionDto>> My() =>
        (await Full().Where(s => s.UserId == this.CurrentUserId()).OrderByDescending(s => s.CreatedAt).ToListAsync())
        .Select(s => s.ToDto()).ToList();

    [HttpPost("subscriptions")]
    public async Task<ActionResult<SubscriptionDto>> Subscribe(SubscribeRequest r)
    {
        var uid = this.CurrentUserId();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT user_id FROM users WHERE user_id = {uid} FOR UPDATE");
        if (!await db.Users.AnyAsync(u => u.UserId == uid && !u.IsBlocked)) return Forbid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT p.plan_id FROM plans p JOIN services s ON s.service_id = p.service_id
            WHERE p.plan_id = {r.PlanId} FOR SHARE OF p, s
            """);
        var plan = await db.Plans.Include(p => p.Service)
            .SingleOrDefaultAsync(p => p.PlanId == r.PlanId && p.IsActive && p.Service.IsActive);
        if (plan is null) return NotFound(new { message = "Тариф не найден" });
        if (await db.Subscriptions.AnyAsync(s => s.UserId == uid && s.PlanId == r.PlanId && s.Status == SubscriptionStatus.Active))
            return Conflict(new { message = "У вас уже есть активная подписка на этот тариф" });

        var today = BusinessTime.Today;
        var now = DateTime.UtcNow;
        var ok = r.CardLast4 != "0000";
        var sub = new Subscription
        {
            UserId = uid, Plan = plan, StartDate = today, EndDate = today.AddDays(plan.PeriodDays), CreatedAt = now,
            AutoRenew = ok && r.AutoRenew, Status = ok ? SubscriptionStatus.Active : SubscriptionStatus.Cancelled,
            CancelledAt = ok ? null : now
        };
        db.Subscriptions.Add(sub);
        db.Payments.Add(new Payment { Subscription = sub, Amount = plan.Price, PaidAt = now,
            CardLast4 = r.CardLast4, Status = ok ? PaymentStatus.Success : PaymentStatus.Failed });
        if (ok)
        {
            db.Notifications.Add(new Notification { UserId = uid, Subscription = sub, CreatedAt = now,
                Message = $"Подписка «{plan.Service.Name} · {plan.Name}» оформлена до {sub.EndDate:dd.MM.yyyy}" });
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { ConstraintName: "uq_active_sub_per_plan" })
        {
            return Conflict(new { message = "У вас уже есть активная подписка на этот тариф" });
        }
        await tx.CommitAsync();
        if (!ok) return UnprocessableEntity(new { message = "Платёж отклонён банком" });
        return (await Full().SingleAsync(s => s.SubscriptionId == sub.SubscriptionId)).ToDto();
    }

    [HttpPatch("subscriptions/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var s = await LockMine(id);
        if (s is null) return NotFound();
        if (s.Status == SubscriptionStatus.Cancelled) return NoContent();
        if (s.Status == SubscriptionStatus.Expired) return Conflict(new { message = "Срок подписки истёк" });
        s.Status = SubscriptionStatus.Cancelled; s.AutoRenew = false; s.CancelledAt = DateTime.UtcNow;
        s.PausedByBlock = false;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpPatch("subscriptions/{id:int}/auto-renew")]
    public async Task<IActionResult> AutoRenew(int id, [FromBody] bool enabled)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var s = await LockMine(id);
        if (s is null) return NotFound();
        if (s.Status != SubscriptionStatus.Active || s.EndDate <= BusinessTime.Today)
            return Conflict(new { message = "Изменить автопродление можно у действующей подписки" });
        s.AutoRenew = enabled;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // «Возобновить» из блока «История»: новая подписка на тот же тариф
    [HttpPost("subscriptions/{id:int}/renew")]
    public async Task<ActionResult<SubscriptionDto>> Renew(int id, RenewRequest request)
    {
        var old = await db.Subscriptions.SingleOrDefaultAsync(x => x.SubscriptionId == id && x.UserId == this.CurrentUserId());
        if (old is null) return NotFound();
        if (old.Status is not (SubscriptionStatus.Expired or SubscriptionStatus.Cancelled))
            return Conflict(new { message = "Возобновление доступно для завершённой подписки" });
        return await Subscribe(new SubscribeRequest(old.PlanId, request.CardLast4, request.AutoRenew));
    }

    [HttpGet("payments/my")]
    public async Task<List<PaymentDto>> Payments(int? year)
    {
        var q = db.Payments.Include(p => p.Subscription).ThenInclude(s => s.Plan).ThenInclude(p => p.Service)
                           .Where(p => p.Subscription.UserId == this.CurrentUserId());
        if (year is not null)
        {
            if (year is < 1900 or >= 9999) return [];
            var from = BusinessTime.StartUtc(new DateOnly(year.Value, 1, 1));
            var to = BusinessTime.StartUtc(new DateOnly(year.Value + 1, 1, 1));
            q = q.Where(p => p.PaidAt >= from && p.PaidAt < to);
        }
        return (await q.OrderByDescending(p => p.PaidAt).ToListAsync()).Select(p => p.ToDto()).ToList();
    }

    private async Task<Subscription?> LockMine(int id)
    {
        var userId = this.CurrentUserId();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT user_id FROM users WHERE user_id = {userId} FOR UPDATE");
        return await db.Subscriptions.FromSqlInterpolated($"""
            SELECT s.* FROM subscriptions s JOIN users u ON u.user_id = s.user_id
            WHERE s.subscription_id = {id} AND s.user_id = {userId} AND NOT u.is_blocked FOR UPDATE OF s
            """).SingleOrDefaultAsync();
    }
}
