using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers;

[ApiController, Route("api/notifications"), Authorize(Policy = "Client")]
public class NotificationsController(AppDbContext db) : ControllerBase
{
    [HttpGet("my")]
    public async Task<List<NotificationDto>> My() =>
        await db.Notifications.Where(n => n.UserId == this.CurrentUserId()).OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto(n.NotificationId, n.Message, n.CreatedAt, n.IsRead)).ToListAsync();

    [HttpPatch("read-all")]
    public async Task<IActionResult> ReadAll()
    {
        await db.Notifications.Where(n => n.UserId == this.CurrentUserId() && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        return NoContent();
    }
}
