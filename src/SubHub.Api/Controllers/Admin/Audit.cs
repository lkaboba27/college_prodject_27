using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;

namespace SubHub.Api.Controllers.Admin;

public static class Audit
{
    public static void Log(AppDbContext db, int adminId, string action, string entity, int? id) =>
        db.AuditLog.Add(new AuditLog { AdminId = adminId, Action = action, Entity = entity, EntityId = id, CreatedAt = DateTime.UtcNow });
}
