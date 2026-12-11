using System.Collections.Generic;
using System.Threading.Tasks;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Application.Interfaces;

public interface IAlertService
{
    Task<List<SafetyAlert>> GetPendingAlertsAsync();
    Task<List<IncidentActionLog>> GetActionHistoryAsync();
    Task<List<AppNotification>> GetNotificationsAsync();
    Task<AppSetting> GetSettingsAsync();
    Task<ServiceResult> UpdateSettingsAsync(AppSetting updated);

    // Workflow 1: Ingest CV Alert + Video Snapshot
    Task<ServiceResult> IngestCvAlertAsync(SafetyAlert incomingAlert, bool verifyFileExists = true);

    // Workflow 2 + Option A: Transactional Resolution
    Task<ServiceResult> ResolveAlertTransactionAsync(int alertId, string officerName, string actionTaken, string remarks, bool isFalsePositive = false);

    Task MarkNotificationReadAsync(int notificationId);
    Task MarkAllNotificationsReadAsync();
}
