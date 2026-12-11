using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Application.Services;

public record ServiceResult(bool Success, string Message);

public class AlertService : IAlertService
{
    private readonly IAlertRepository _repo;

    public AlertService(IAlertRepository repo)
    {
        _repo = repo;
    }

    public Task<List<SafetyAlert>> GetPendingAlertsAsync() => _repo.GetPendingAlertsAsync();
    public Task<List<IncidentActionLog>> GetActionHistoryAsync() => _repo.GetActionHistoryAsync();
    public Task<List<AppNotification>> GetNotificationsAsync() => _repo.GetNotificationsAsync();
    public Task<AppSetting> GetSettingsAsync() => _repo.GetSettingsAsync();
    public Task MarkNotificationReadAsync(int notificationId) => _repo.MarkNotificationReadAsync(notificationId);

    public async Task MarkAllNotificationsReadAsync()
    {
        var notifications = await _repo.GetNotificationsAsync();
        foreach (var notification in notifications)
        {
            if (!notification.IsRead)
                await _repo.MarkNotificationReadAsync(notification.Id);
        }
    }

    public async Task<ServiceResult> UpdateSettingsAsync(AppSetting updated)
    {
        if (string.IsNullOrWhiteSpace(updated.VideoStorageDirectory))
            return new ServiceResult(false, "Snapshot storage directory cannot be empty.");

        if (string.IsNullOrWhiteSpace(updated.ActiveOfficerName))
            return new ServiceResult(false, "Default safety officer name is required.");

        if (updated.MinConfidenceThreshold is < 0.1 or > 1.0)
            return new ServiceResult(false, "Confidence threshold must be between 10% and 100%.");

        await _repo.UpdateSettingsAsync(updated);
        return new ServiceResult(true, "System settings updated and persisted.");
    }

    // WORKFLOW 1: Ingest & Validate External CV Alert + Snapshot Video
    public async Task<ServiceResult> IngestCvAlertAsync(SafetyAlert incomingAlert, bool verifyFileExists = true)
    {
        if (string.IsNullOrWhiteSpace(incomingAlert.ExternalEventId) ||
            string.IsNullOrWhiteSpace(incomingAlert.CameraId) ||
            string.IsNullOrWhiteSpace(incomingAlert.ViolationType))
        {
            return new ServiceResult(false, "Rejected: Missing required Camera ID, Event ID, or Violation Type.");
        }

        if (string.IsNullOrWhiteSpace(incomingAlert.SnapshotVideoPath) ||
            (verifyFileExists && !File.Exists(incomingAlert.SnapshotVideoPath)))
        {
            return new ServiceResult(false, $"Rejected: Snapshot video not found at '{incomingAlert.SnapshotVideoPath}'.");
        }

        var settings = await _repo.GetSettingsAsync();
        if (incomingAlert.ConfidenceScore < settings.MinConfidenceThreshold)
        {
            return new ServiceResult(false, $"Rejected: Confidence ({incomingAlert.ConfidenceScore:P0}) below threshold ({settings.MinConfidenceThreshold:P0}).");
        }

        if (await _repo.AlertExistsByExternalIdAsync(incomingAlert.ExternalEventId))
        {
            return new ServiceResult(false, $"Rejected: Duplicate CV event '{incomingAlert.ExternalEventId}'.");
        }

        incomingAlert.Status = AlertStatus.Pending;
        incomingAlert.Notification = new AppNotification
        {
            Message = $"[{incomingAlert.CameraId}] {incomingAlert.ViolationType} detected in {incomingAlert.ZoneName}.",
            IsRead = false,
            CreatedAt = incomingAlert.DetectedAt
        };

        await _repo.AddAlertWithNotificationAsync(incomingAlert);
        return new ServiceResult(true, $"Alert {incomingAlert.ExternalEventId} logged and notification dispatched.");
    }

    // WORKFLOW 2 + ADVANCED CAPABILITY OPTION A: Transactional Resolution
    public async Task<ServiceResult> ResolveAlertTransactionAsync(
        int alertId,
        string officerName,
        string actionTaken,
        string remarks,
        bool isFalsePositive = false)
    {
        if (string.IsNullOrWhiteSpace(officerName) ||
            string.IsNullOrWhiteSpace(actionTaken) ||
            string.IsNullOrWhiteSpace(remarks))
        {
            return new ServiceResult(false, "Validation failed: Officer name, action taken, and remarks are required.");
        }

        var alert = await _repo.GetAlertWithNotificationByIdAsync(alertId);
        if (alert == null)
            return new ServiceResult(false, "Alert record no longer exists.");

        if (alert.Status != AlertStatus.Pending)
            return new ServiceResult(false, "Alert has already been processed by another officer.");

        alert.Status = isFalsePositive ? AlertStatus.Dismissed : AlertStatus.Resolved;

        if (alert.Notification != null)
        {
            alert.Notification.IsRead = true;
        }

        var log = new IncidentActionLog
        {
            SafetyAlertId = alert.Id,
            OfficerName = officerName.Trim(),
            ActionTaken = actionTaken.Trim(),
            Remarks = remarks.Trim(),
            ResolvedAt = DateTime.Now
        };

        try
        {
            await _repo.ResolveAlertAtomicallyAsync(alert, log);
            return new ServiceResult(true, $"Incident {alert.ExternalEventId} resolved and moved to Action History.");
        }
        catch (Exception ex)
        {
            return new ServiceResult(false, $"Transaction failed and rolled back: {ex.Message}");
        }
    }
}
