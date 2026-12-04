// Services/SubscriptionMaintenanceService.cs
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Controllers.Admin;

namespace SubHub.Api.Services;

public class SubscriptionMaintenanceService(IServiceScopeFactory scopes, IConfiguration cfg,
                                            ILogger<SubscriptionMaintenanceService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await RunOnce(ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "Обслуживание подписок не выполнено. Повтор через минуту.");
                await Task.Delay(TimeSpan.FromMinutes(1), ct);
                continue;
            }
            var now = DateTime.UtcNow;
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(now, BusinessTime.Zone);
            var next = localNow.Date.AddHours(Math.Clamp(cfg.GetValue("Maintenance:RunAtHour", 3), 0, 23));
            if (next <= localNow) next = next.AddDays(1);
            await Task.Delay(TimeZoneInfo.ConvertTimeToUtc(next, BusinessTime.Zone) - now, ct);
        }
    }

    public async Task<MaintenanceRun> RunOnce(CancellationToken ct, int? adminId = null)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var days = Math.Clamp(cfg.GetValue("Maintenance:NotifyDaysBefore", 3), 1, 365);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var r = await db.Database.SqlQuery<MaintenanceResult>(
            $"SELECT expired_count AS expired, renewed_count AS renewed FROM process_expired_subscriptions()").SingleAsync(ct);
        var n = await db.Database.SqlQuery<int>($"SELECT create_expiry_notifications({days}) AS \"Value\"").SingleAsync(ct);

        if (adminId is int id)
        {
            Audit.Log(db, id, "run", "maintenance", null);
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        log.LogInformation("Maintenance: expired={E}, renewed={R}, notifications={N}", r.Expired, r.Renewed, n);
        return new MaintenanceRun(r.Expired, r.Renewed, n);
    }

    public record MaintenanceResult(int Expired, int Renewed);
    public record MaintenanceRun(int Expired, int Renewed, int Notifications);
}
