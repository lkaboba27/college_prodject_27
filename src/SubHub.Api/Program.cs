using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using SubHub.Api.Data;
using SubHub.Api.Data.Entities;
using SubHub.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// БД
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Укажите ConnectionStrings__Default.");
var dsb = new NpgsqlDataSourceBuilder(connection);
dsb.MapEnum<SubscriptionStatus>("subscription_status");
dsb.MapEnum<PaymentStatus>("payment_status");
builder.Services.AddSingleton(_ => dsb.Build());
builder.Services.AddDbContext<AppDbContext>((services, o) =>
    o.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>()).UseSnakeCaseNamingConvention());

// JWT
var jwt = builder.Configuration.GetSection("Jwt");
var key = jwt["Key"];
if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
    throw new InvalidOperationException("Укажите Jwt__Key длиной от 32 байт.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt["Issuer"],
        ValidateAudience = true, ValidAudience = jwt["Audience"],
        ValidateLifetime = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ClockSkew = TimeSpan.Zero
    };
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                context.Fail("Недействительный токен");
                return;
            }
            var role = principal.FindFirstValue(ClaimTypes.Role);
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            if (!await db.Users.AnyAsync(u => u.UserId == id && !u.IsBlocked && u.Role.Name == role,
                    context.HttpContext.RequestAborted))
                context.Fail("Сессия недействительна");
        }
    };
});
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Admin",  p => p.RequireRole("admin"));   // только WPF-администратор
    o.AddPolicy("Client", p => p.RequireRole("user"));    // только веб-пользователь
});

builder.Services.AddScoped<TokenService>();
builder.Services.AddSingleton<SubscriptionMaintenanceService>();
builder.Services.AddHostedService(s => s.GetRequiredService<SubscriptionMaintenanceService>());
var statePath = builder.Configuration["SubHub:StatePath"] ?? Path.Combine(builder.Environment.ContentRootPath, "runtime");
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(statePath, "data-protection")));
builder.Services.AddProblemDetails();
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    { In = Microsoft.OpenApi.Models.ParameterLocation.Header, Name = "Authorization",
      Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http, Scheme = "bearer" });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement {
        { new Microsoft.OpenApi.Models.OpenApiSecurityScheme { Reference = new Microsoft.OpenApi.Models.OpenApiReference
            { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() } });
});
var app = builder.Build();

app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseDefaultFiles();      // wwwroot/index.html — веб-клиент
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
