// Data/Entities/Enums.cs
namespace SubHub.Api.Data.Entities;
public enum SubscriptionStatus { Active, Paused, Expired, Cancelled }
public enum PaymentStatus { Pending, Success, Failed, Refunded }

// Data/Entities/Role.cs
public class Role { public int RoleId { get; set; } public string Name { get; set; } = ""; }

// Data/Entities/User.cs
public class User
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsBlocked { get; set; }
    public List<Subscription> Subscriptions { get; set; } = new();
}

// Data/Entities/Category.cs
public class Category { public int CategoryId { get; set; } public string Name { get; set; } = ""; }

// Data/Entities/Service.cs
public class Service
{
    public int ServiceId { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? LogoUrl { get; set; }
    public string Color { get; set; } = "#4f46e5";
    public bool IsActive { get; set; } = true;
    public List<Plan> Plans { get; set; } = new();
}

// Data/Entities/Plan.cs
public class Plan
{
    public int PlanId { get; set; }
    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int PeriodDays { get; set; }
    public string? Features { get; set; }
    public bool IsPopular { get; set; }
    public bool IsActive { get; set; } = true;
}

// Data/Entities/Subscription.cs
public class Subscription
{
    public int SubscriptionId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool AutoRenew { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public bool PausedByBlock { get; set; }
    public List<Payment> Payments { get; set; } = new();
}

// Data/Entities/Payment.cs
public class Payment
{
    public int PaymentId { get; set; }
    public int SubscriptionId { get; set; }
    public Subscription Subscription { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Success;
    public string Method { get; set; } = "card";
    public string? CardLast4 { get; set; }
}

// Data/Entities/Notification.cs
public class Notification
{
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public int? SubscriptionId { get; set; }
    public Subscription? Subscription { get; set; }
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
}

// Data/Entities/AuditLog.cs
public class AuditLog
{
    public int LogId { get; set; }
    public int AdminId { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public int? EntityId { get; set; }
    public DateTime CreatedAt { get; set; }
}
