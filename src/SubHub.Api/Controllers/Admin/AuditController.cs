using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

[ApiController, Route("api/admin/audit"), Authorize(Policy = "Admin")]
public class AuditController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<object> All(int take = 200) =>
        await db.AuditLog.OrderByDescending(a => a.LogId).Take(Math.Clamp(take, 1, 1000))
            .Join(db.Users, a => a.AdminId, u => u.UserId,
                  (a, u) => new { a.LogId, a.CreatedAt, Admin = u.Email, a.Action, a.Entity, a.EntityId })
            .OrderByDescending(a => a.LogId).ToListAsync();
}
