using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Dtos;
using SubHub.Api.Services;
using Npgsql;
using System.Text;

namespace SubHub.Api.Controllers;

[ApiController, Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens) : ControllerBase
{
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest r)
    {
        var email = r.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return Conflict(new { message = "Пользователь с таким email уже существует" });
        if (Encoding.UTF8.GetByteCount(r.Password) > 72)
            return BadRequest(new { message = "Пароль должен занимать не более 72 байт" });

        var role = await db.Roles.SingleAsync(x => x.Name == "user");
        var u = new User { Email = email, FullName = r.FullName.Trim(),
                           PasswordHash = BCrypt.Net.BCrypt.HashPassword(r.Password), Role = role, CreatedAt = DateTime.UtcNow };
        db.Users.Add(u);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new { message = "Пользователь с таким email уже существует" });
        }
        return new AuthResponse(tokens.Create(u), u.UserId, u.FullName, role.Name);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest r)
    {
        var email = r.Email.Trim().ToLowerInvariant();
        var u = await db.Users.Include(x => x.Role).SingleOrDefaultAsync(x => x.Email == email);
        if (u is null || Encoding.UTF8.GetByteCount(r.Password) > 72 || !BCrypt.Net.BCrypt.Verify(r.Password, u.PasswordHash))
            return Unauthorized(new { message = "Неверный email или пароль" });
        if (u.IsBlocked) return StatusCode(403, new { message = "Учётная запись заблокирована" });
        return new AuthResponse(tokens.Create(u), u.UserId, u.FullName, u.Role.Name);
    }
}
