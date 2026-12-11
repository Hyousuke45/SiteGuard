using System;

namespace SiteGuard.Domain.Entities;

public enum AlertStatus
{
    Pending = 0,
    Resolved = 1,
    Dismissed = 2
}

public class SafetyAlert
{
    public int Id { get; set; }
    public string ExternalEventId { get; set; } = string.Empty;
    public string CameraId { get; set; } = string.Empty;
    public string ZoneName { get; set; } = string.Empty;
    public string ViolationType { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public string SnapshotVideoPath { get; set; } = string.Empty;
    public DateTime DetectedAt { get; set; } = DateTime.Now;
    public AlertStatus Status { get; set; } = AlertStatus.Pending;

    public AppNotification? Notification { get; set; }
    public IncidentActionLog? ActionLog { get; set; }
}