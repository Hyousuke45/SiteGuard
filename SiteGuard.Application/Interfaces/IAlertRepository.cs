using System.Collections.Generic;
using System.Threading.Tasks;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Application.Interfaces;

public interface IAlertRepository
{
    Task<List<SafetyAlert>> GetPendingAlertsAsync();
    Task<List<IncidentActionLog>> GetActionHistoryAsync();
    Task<List<AppNotification>> GetNotificationsAsync();
    Task<AppSetting> GetSettingsAsync();
    Task UpdateSettingsAsync(AppSetting updated);

    Task<bool> AlertExistsByExternalIdAsync(string externalEventId);
    Task AddAlertWithNotificationAsync(SafetyAlert alert);

    Task<SafetyAlert?> GetAlertWithNotificationByIdAsync(int alertId);
    Task MarkNotificationReadAsync(int notificationId);

    // Executes alert status update + action log + notification update atomically
    Task ResolveAlertAtomicallyAsync(SafetyAlert alert, IncidentActionLog actionLog);
}