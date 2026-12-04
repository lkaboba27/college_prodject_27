using SubHub.Api.Data.Entities;
namespace SubHub.Api.Dtos;

public static class Mapping
{
    public static string[] SplitFeatures(string? f) =>
        string.IsNullOrWhiteSpace(f) ? Array.Empty<string>()
        : f.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static PlanDto ToDto(this Plan p) =>
        new(p.PlanId, p.Name, p.Price, p.PeriodDays, SplitFeatures(p.Features), p.IsPopular, p.IsActive);

    public static ServiceDto ToDto(this Service s, bool withPlans, bool includeInactive = false) =>
        new(s.ServiceId, s.Name, s.Description, s.Color, s.Category.Name, s.CategoryId,
            s.Plans.Where(p => p.IsActive).Select(p => p.Price).DefaultIfEmpty(0).Min(), s.IsActive,
            withPlans ? s.Plans.Where(p => includeInactive || p.IsActive).OrderBy(p => p.Price).Select(ToDto).ToList() : null,
            s.Plans.Any(p => p.IsActive));

    public static SubscriptionDto ToDto(this Subscription s) =>
        new(s.SubscriptionId, s.UserId, s.User?.FullName, s.User?.Email,
            s.Plan.Service.Name, s.Plan.Service.Color, s.Plan.Name, s.Plan.Price, s.Plan.PeriodDays,
            s.Status.ToString().ToLowerInvariant(), s.StartDate, s.EndDate, s.AutoRenew);

    public static PaymentDto ToDto(this Payment p) =>
        new(p.PaymentId, p.PaidAt, p.Subscription.Plan.Service.Name, p.Subscription.Plan.Name,
            p.CardLast4, p.Status.ToString().ToLowerInvariant(), p.Amount);
}
