using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/users"), Authorize(Policy = "Admin")]
public class UsersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<List<UserAdminDto>> All(string? search) =>
        await db.Users.Include(u => u.Role)
            .Where(u => search == null || EF.Functions.ILike(u.Email, $"%{search}%") || EF.Functions.ILike(u.FullName, $"%{search}%"))
            .OrderBy(u => u.FullName)
            .Select(u => new UserAdminDto(u.UserId, u.Email, u.FullName, u.Role.Name, u.CreatedAt, u.IsBlocked,
                u.Subscriptions.Count(s => s.Status == SubscriptionStatus.Active)))
            .ToListAsync();

    [HttpPatch("{id:int}/block")]
    public async Task<IActionResult> Block(int id, [FromBody] bool blocked)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT user_id FROM users WHERE user_id = {id} FOR UPDATE");
        var u = await db.Users.Include(x => x.Role).SingleOrDefaultAsync(x => x.UserId == id);
        if (u is null) return NotFound();
        if (u.Role.Name != "user") return BadRequest(new { message = "Можно блокировать только пользователей" });
        if (u.IsBlocked == blocked) return NoContent();
        u.IsBlocked = blocked;
        if (blocked)
        {
            await db.Subscriptions.Where(s => s.UserId == id && s.Status == SubscriptionStatus.Active)
                .ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SubscriptionStatus.Paused)
                    .SetProperty(s => s.PausedByBlock, true));
        }
        else
        {
            var today = BusinessTime.Today;
            var held = db.Subscriptions.Where(s => s.UserId == id && s.Status == SubscriptionStatus.Paused && s.PausedByBlock);
            await held.Where(s => s.EndDate <= today).ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SubscriptionStatus.Expired)
                .SetProperty(s => s.PausedByBlock, false).SetProperty(s => s.AutoRenew, false));
            await held.Where(s => s.EndDate > today).ExecuteUpdateAsync(x => x.SetProperty(s => s.Status, SubscriptionStatus.Active)
                .SetProperty(s => s.PausedByBlock, false));
        }
        Audit.Log(db, this.CurrentUserId(), blocked ? "block" : "unblock", "user", id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
}
