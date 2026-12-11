using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Infrastructure.Persistence;

public class AlertRepository : IAlertRepository
{
    private readonly AppDbContext _db;

    public AlertRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<SafetyAlert>> GetPendingAlertsAsync() =>
        _db.SafetyAlerts
            .Where(a => a.Status == AlertStatus.Pending)
            .OrderByDescending(a => a.DetectedAt)
            .ToListAsync();

    public Task<List<IncidentActionLog>> GetActionHistoryAsync() =>
        _db.IncidentActionLogs
            .Include(l => l.SafetyAlert)
            .OrderByDescending(l => l.ResolvedAt)
            .ToListAsync();

    public Task<List<AppNotification>> GetNotificationsAsync() =>
        _db.Notifications
            .Include(n => n.SafetyAlert)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();

    public async Task<AppSetting> GetSettingsAsync()
    {
        var setting = await _db.Settings.FirstOrDefaultAsync(s => s.Id == 1);
        if (setting == null)
        {
            setting = new AppSetting
            {
                Id = 1,
                VideoStorageDirectory = System.IO.Path.Combine(
                    System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                    "SiteGuardCV", "Snapshots"),
                ActiveOfficerName = "Safety Officer Reyes",
                MinConfidenceThreshold = 0.75
            };
            _db.Settings.Add(setting);
            await _db.SaveChangesAsync();
        }
        return setting;
    }

    public async Task UpdateSettingsAsync(AppSetting updated)
    {
        var existing = await GetSettingsAsync();
        existing.VideoStorageDirectory = updated.VideoStorageDirectory.Trim();
        existing.ActiveOfficerName = updated.ActiveOfficerName.Trim();
        existing.MinConfidenceThreshold = updated.MinConfidenceThreshold;
        await _db.SaveChangesAsync();
    }

    public Task<bool> AlertExistsByExternalIdAsync(string externalEventId) =>
        _db.SafetyAlerts.AnyAsync(a => a.ExternalEventId == externalEventId);

    public async Task AddAlertWithNotificationAsync(SafetyAlert alert)
    {
        _db.SafetyAlerts.Add(alert);
        await _db.SaveChangesAsync();
    }

    public Task<SafetyAlert?> GetAlertWithNotificationByIdAsync(int alertId) =>
        _db.SafetyAlerts
            .Include(a => a.Notification)
            .FirstOrDefaultAsync(a => a.Id == alertId);

    public async Task MarkNotificationReadAsync(int notificationId)
    {
        var notif = await _db.Notifications.FindAsync(notificationId);
        if (notif != null && !notif.IsRead)
        {
            notif.IsRead = true;
            await _db.SaveChangesAsync();
        }
    }

    public async Task ResolveAlertAtomicallyAsync(SafetyAlert alert, IncidentActionLog actionLog)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // Alert is already tracked by AppDbContext; adding log + saving commits all changes atomically
            _db.IncidentActionLogs.Add(actionLog);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}