namespace SubHub.Desktop.Services;

public record AuthResponse(string Token, int UserId, string FullName, string Role);
public record CategoryDto(int CategoryId, string Name);
public record PlanDto(int PlanId, string Name, decimal Price, int PeriodDays, string[] Features, bool IsPopular, bool IsActive)
{ public string FeaturesText => string.Join(", ", Features); }
public record ServiceDto(int ServiceId, string Name, string? Description, string Color, string CategoryName,
                         int CategoryId, decimal MinPrice, bool IsActive, List<PlanDto>? Plans)
{ public int PlansCount => Plans?.Count ?? 0; }
public record SubscriptionDto(int SubscriptionId, int UserId, string? UserName, string? Email,
    string ServiceName, string Color, string PlanName, decimal Price, int PeriodDays,
    string Status, DateOnly StartDate, DateOnly EndDate, bool AutoRenew)
{
    public string StatusText => Status switch { "active" => "Активна", "paused" => "Приостановлена",
        "expired" => "Истекла", "cancelled" => "Отменена", _ => Status };
    public string AutoRenewText => AutoRenew ? "Да" : "Нет";
}
public record UserAdminDto(int UserId, string Email, string FullName, string Role, DateTime CreatedAt, bool IsBlocked, int ActiveSubs);
public record RevenuePoint(DateOnly Month, decimal Revenue, int PaymentsCount);
public record TopService(int ServiceId, string Name, string Color, int ActiveSubs, decimal TotalRevenue);
public record EventRow(DateTime At, string Kind, string Email, string Details);
public record DashboardDto(int ActiveSubs, decimal MonthRevenue, int ExpiringIn7Days, int FailedPayments7Days,
    List<RevenuePoint> Revenue, List<TopService> TopServices, List<EventRow> LastEvents);
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);
public record ServiceUpsert(int CategoryId, string Name, string? Description, string Color, bool IsActive);
public record PlanUpsert(int ServiceId, string Name, decimal Price, int PeriodDays, string? Features, bool IsPopular, bool IsActive);
public record AuditRow(int LogId, DateTime CreatedAt, string Admin, string Action, string Entity, int? EntityId);

public record StatusCount(string Status, int Count)
{ public string StatusText => Status switch { "active" => "Активна", "paused" => "Приостановлена", "expired" => "Истекла", "cancelled" => "Отменена", _ => Status }; }
