using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/reports"), Authorize(Policy = "Admin")]
public class ReportsController(AppDbContext db) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<DashboardDto> Dashboard()
    {
        var today = BusinessTime.Today;
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var fromMonth = BusinessTime.StartUtc(monthStart);
        var toMonth = BusinessTime.StartUtc(monthStart.AddMonths(1));
        var fromWeek = BusinessTime.StartUtc(today.AddDays(-6));
        var toWeek = BusinessTime.StartUtc(today.AddDays(1));
        var active = await db.Subscriptions.CountAsync(s => s.Status == SubscriptionStatus.Active);
        var revenue = await db.Payments.Where(p => p.Status == PaymentStatus.Success && p.PaidAt >= fromMonth && p.PaidAt < toMonth)
            .SumAsync(p => (decimal?)p.Amount) ?? 0;
        var expiring = await db.Subscriptions.CountAsync(s => s.Status == SubscriptionStatus.Active && s.EndDate <= today.AddDays(7) && s.EndDate >= today);
        var failed = await db.Payments.CountAsync(p => p.Status == PaymentStatus.Failed && p.PaidAt >= fromWeek && p.PaidAt < toWeek);

        var revenueSeries = await RevenueBetween(monthStart.AddMonths(-5), today.AddDays(1));
        var top = await TopServices();
        var events = await db.Payments.Include(p => p.Subscription).ThenInclude(s => s.User)
            .Include(p => p.Subscription).ThenInclude(s => s.Plan).ThenInclude(pl => pl.Service)
            .OrderByDescending(p => p.PaidAt).ThenByDescending(p => p.PaymentId).Take(8)
            .Select(p => new { p.PaidAt, p.Status, p.Subscription.User.Email, Service = p.Subscription.Plan.Service.Name,
                Plan = p.Subscription.Plan.Name, p.Amount })
            .ToListAsync();
        return new DashboardDto(active, revenue, expiring, failed, revenueSeries, top, events.Select(p => new EventRow(p.PaidAt,
            p.Status == PaymentStatus.Failed ? "Платёж отклонён" : "Платёж",
            p.Email, $"{p.Service} · {p.Plan} · {p.Amount.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))} ₽")).ToList());
    }

    [HttpGet("revenue")]
    public async Task<ActionResult<List<RevenuePoint>>> Revenue(DateOnly from, DateOnly to)
    {
        if (from.Year < 1900 || from >= to || to.DayNumber - from.DayNumber > 3660)
            return BadRequest(new { message = "Укажите корректный период до 10 лет" });
        return await RevenueBetween(from, to);
    }

    private Task<List<RevenuePoint>> RevenueBetween(DateOnly from, DateOnly to) =>
        db.Database.SqlQuery<RevenuePoint>($"""
            SELECT date_trunc('month', paid_at AT TIME ZONE 'Europe/Moscow')::date AS month,
                   sum(amount) AS revenue, count(*)::int AS payments_count
            FROM payments WHERE status = 'success' AND paid_at >= {BusinessTime.StartUtc(from)} AND paid_at < {BusinessTime.StartUtc(to)}
            GROUP BY 1 ORDER BY 1
            """).ToListAsync();

    [HttpGet("top-services")]
    public async Task<List<TopService>> TopServices() =>
        await db.Database.SqlQuery<TopService>($"""
            SELECT service_id, name, color, active_subs::int, total_revenue
            FROM v_top_services ORDER BY active_subs DESC, name, service_id
            """).ToListAsync();

    [HttpGet("status-summary")]
    public async Task<object> StatusSummary()
    {
        var counts = await db.Subscriptions.GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        return counts.OrderBy(g => g.Status).Select(g => new { Status = g.Status.ToString().ToLowerInvariant(), g.Count });
    }
    [HttpPost("run-maintenance")]
    public async Task<IActionResult> RunMaintenance([FromServices] SubscriptionMaintenanceService maintenance)
    {
        return Ok(await maintenance.RunOnce(HttpContext.RequestAborted, this.CurrentUserId()));
    }
}
