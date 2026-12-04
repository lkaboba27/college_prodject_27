using Microsoft.EntityFrameworkCore;
using SubHub.Api.Data.Entities;

namespace SubHub.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // PostgreSQL enum-типы из 01_schema.sql
        mb.HasPostgresEnum<SubscriptionStatus>(name: "subscription_status");
        mb.HasPostgresEnum<PaymentStatus>(name: "payment_status");

        mb.Entity<AuditLog>().ToTable("audit_log");
        mb.Entity<AuditLog>().HasKey(a => a.LogId);

        mb.Entity<User>().HasIndex(u => u.Email).IsUnique();
        mb.Entity<Plan>().Property(p => p.Price).HasColumnType("numeric(10,2)");
        mb.Entity<Payment>().Property(p => p.Amount).HasColumnType("numeric(10,2)");
        mb.Entity<Plan>().HasOne(p => p.Service).WithMany(s => s.Plans).OnDelete(DeleteBehavior.Cascade);
    }
}
