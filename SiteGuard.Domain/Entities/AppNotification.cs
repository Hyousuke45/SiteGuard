using System;

namespace SiteGuard.Domain.Entities;

public class AppNotification
{
    public int Id { get; set; }
    public int SafetyAlertId { get; set; }
    public SafetyAlert SafetyAlert { get; set; } = null!;

    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}