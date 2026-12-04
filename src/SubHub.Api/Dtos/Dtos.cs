using System.ComponentModel.DataAnnotations;

namespace SubHub.Api.Dtos;

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, StringLength(72, MinimumLength = 6)] string Password,
    [Required, MaxLength(150)] string FullName);
public record LoginRequest([Required, MaxLength(255)] string Email, [Required, MaxLength(72)] string Password);
public record AuthResponse(string Token, int UserId, string FullName, string Role);

public record CategoryDto(int CategoryId, string Name);
public record PlanDto(int PlanId, string Name, decimal Price, int PeriodDays, string[] Features, bool IsPopular, bool IsActive);
public record ServiceDto(int ServiceId, string Name, string? Description, string Color, string CategoryName,
                         int CategoryId, decimal MinPrice, bool IsActive, List<PlanDto>? Plans, bool HasActivePlans);

public record SubscribeRequest([Range(1, int.MaxValue)] int PlanId,
    [Required, RegularExpression("^[0-9]{4}$", ErrorMessage = "Укажите четыре цифры карты")] string CardLast4, bool AutoRenew);
public record RenewRequest(
    [Required, RegularExpression("^[0-9]{4}$", ErrorMessage = "Укажите четыре цифры карты")] string CardLast4, bool AutoRenew);
public record SubscriptionDto(int SubscriptionId, int UserId, string? UserName, string? Email,
    string ServiceName, string Color, string PlanName, decimal Price, int PeriodDays,
    string Status, DateOnly StartDate, DateOnly EndDate, bool AutoRenew);
public record PaymentDto(int PaymentId, DateTime PaidAt, string ServiceName, string PlanName,
    string? CardLast4, string Status, decimal Amount);
public record NotificationDto(int NotificationId, string Message, DateTime CreatedAt, bool IsRead);

public record ServiceUpsert([Range(1, int.MaxValue)] int CategoryId, [Required, MaxLength(150)] string Name,
    [MaxLength(10000)] string? Description, [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string Color, bool IsActive);
public record PlanUpsert([Range(1, int.MaxValue)] int ServiceId, [Required, MaxLength(100)] string Name,
    [Range(typeof(decimal), "0", "999999")] decimal Price, [Range(1, 3650)] int PeriodDays,
    [MaxLength(10000)] string? Features, bool IsPopular, bool IsActive);
public record UserAdminDto(int UserId, string Email, string FullName, string Role, DateTime CreatedAt, bool IsBlocked, int ActiveSubs);

public record DashboardDto(int ActiveSubs, decimal MonthRevenue, int ExpiringIn7Days, int FailedPayments7Days,
    List<RevenuePoint> Revenue, List<TopService> TopServices, List<EventRow> LastEvents);
public record RevenuePoint(DateOnly Month, decimal Revenue, int PaymentsCount);
public record TopService(int ServiceId, string Name, string Color, int ActiveSubs, decimal TotalRevenue);
public record EventRow(DateTime At, string Kind, string Email, string Details);
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);
