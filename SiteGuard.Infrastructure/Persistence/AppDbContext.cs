using Microsoft.EntityFrameworkCore;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public DbSet<SafetyAlert> SafetyAlerts => Set<SafetyAlert>();
    public DbSet<IncidentActionLog> IncidentActionLogs => Set<IncidentActionLog>();
    public DbSet<AppNotification> Notifications => Set<AppNotification>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Enforce unique external CV event ID to block duplicate alerts
        modelBuilder.Entity<SafetyAlert>()
            .HasIndex(a => a.ExternalEventId)
            .IsUnique();

        // 1-to-1 relationship: Alert -> ActionLog
        modelBuilder.Entity<SafetyAlert>()
            .HasOne(a => a.ActionLog)
            .WithOne(l => l.SafetyAlert)
            .HasForeignKey<IncidentActionLog>(l => l.SafetyAlertId)
            .OnDelete(DeleteBehavior.Restrict);

        // 1-to-1 relationship: Alert -> Notification
        modelBuilder.Entity<SafetyAlert>()
            .HasOne(a => a.Notification)
            .WithOne(n => n.SafetyAlert)
            .HasForeignKey<AppNotification>(n => n.SafetyAlertId)
            .OnDelete(DeleteBehavior.Cascade);

        // Seed default settings row
        modelBuilder.Entity<AppSetting>().HasData(new AppSetting { Id = 1 });
    }
}