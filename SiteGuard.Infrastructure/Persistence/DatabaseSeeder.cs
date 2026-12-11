using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        // 1. Ensure default settings exist (Id = 1) with a valid snapshot directory
        string defaultSnapshotDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SiteGuardCV",
            "Snapshots");

        var settings = await db.Settings.FirstOrDefaultAsync(s => s.Id == 1);
        if (settings == null)
        {
            settings = new AppSetting
            {
                Id = 1,
                VideoStorageDirectory = defaultSnapshotDir,
                ActiveOfficerName = "Engr. Marco Reyes",
                MinConfidenceThreshold = 0.75
            };
            db.Settings.Add(settings);
            await db.SaveChangesAsync();
        }
        else if (string.IsNullOrWhiteSpace(settings.VideoStorageDirectory))
        {
            settings.VideoStorageDirectory = defaultSnapshotDir;
            if (string.IsNullOrWhiteSpace(settings.ActiveOfficerName))
                settings.ActiveOfficerName = "Engr. Marco Reyes";
            await db.SaveChangesAsync();
        }

        Directory.CreateDirectory(settings.VideoStorageDirectory);

        // 2. Only seed operational records if the database has no alerts yet
        // (Preserves all user changes across normal shutdown and restart)
        if (await db.SafetyAlerts.AnyAsync())
            return;

        string CreateDemoEvidence(string fileName)
        {
            string fullPath = Path.Combine(settings.VideoStorageDirectory, fileName);
            if (!File.Exists(fullPath))
                File.WriteAllText(fullPath, $"SiteGuard demo evidence placeholder: {fileName}. No recorded footage.");
            return fullPath;
        }

        var now = DateTime.Now;

        // --- PENDING ALERTS (Active Dashboard + Unread Notifications) ---
        var alert1 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-081422",
            CameraId = "CAM-01-SCAFFOLD",
            ZoneName = "East Wing High-Rise Scaffolding",
            ViolationType = "Missing Safety Harness & Hard Hat",
            ConfidenceScore = 0.96,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam01_harness_0814.demo"),
            DetectedAt = now.AddMinutes(-12),
            Status = AlertStatus.Pending,
            Notification = new AppNotification
            {
                Message = "[CAM-01-SCAFFOLD] Missing Safety Harness & Hard Hat detected in East Wing High-Rise Scaffolding.",
                IsRead = false,
                CreatedAt = now.AddMinutes(-12)
            }
        };

        var alert2 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-082905",
            CameraId = "CAM-04-CRANE",
            ZoneName = "Tower Crane Swing Perimeter",
            ViolationType = "Unauthorized Entry in Red Hazard Zone",
            ConfidenceScore = 0.91,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam04_hazard_0829.demo"),
            DetectedAt = now.AddMinutes(-27),
            Status = AlertStatus.Pending,
            Notification = new AppNotification
            {
                Message = "[CAM-04-CRANE] Unauthorized Entry in Red Hazard Zone detected in Tower Crane Swing Perimeter.",
                IsRead = false,
                CreatedAt = now.AddMinutes(-27)
            }
        };

        var alert3 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-084510",
            CameraId = "CAM-02-EXCAVATION",
            ZoneName = "North Foundation Trench Pit B",
            ViolationType = "No High-Visibility Vest Detected",
            ConfidenceScore = 0.85,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam02_vest_0845.demo"),
            DetectedAt = now.AddMinutes(-44),
            Status = AlertStatus.Pending,
            Notification = new AppNotification
            {
                Message = "[CAM-02-EXCAVATION] No High-Visibility Vest Detected in North Foundation Trench Pit B.",
                IsRead = false,
                CreatedAt = now.AddMinutes(-44)
            }
        };

        var alert4 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-090318",
            CameraId = "CAM-01-SCAFFOLD",
            ZoneName = "East Wing High-Rise Scaffolding",
            ViolationType = "Unsecured Edge / Missing Fall Arrest",
            ConfidenceScore = 0.89,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam01_edge_0903.demo"),
            DetectedAt = now.AddHours(-1).AddMinutes(-15),
            Status = AlertStatus.Pending,
            Notification = new AppNotification
            {
                Message = "[CAM-01-SCAFFOLD] Unsecured Edge / Missing Fall Arrest detected in East Wing High-Rise Scaffolding.",
                IsRead = false,
                CreatedAt = now.AddHours(-1).AddMinutes(-15)
            }
        };

        // --- ALREADY RESOLVED ALERTS (Action History + Read Notifications) ---
        var resolved1 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-071044",
            CameraId = "CAM-03-GATE",
            ZoneName = "Heavy Equipment Access Gate",
            ViolationType = "Missing Hard Hat",
            ConfidenceScore = 0.94,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam03_gate_0710.demo"),
            DetectedAt = now.AddHours(-3),
            Status = AlertStatus.Resolved,
            Notification = new AppNotification
            {
                Message = "[CAM-03-GATE] Missing Hard Hat detected in Heavy Equipment Access Gate.",
                IsRead = true,
                CreatedAt = now.AddHours(-3)
            },
            ActionLog = new IncidentActionLog
            {
                OfficerName = "Engr. Marco Reyes",
                ActionTaken = "Issued PPE & Verified Compliance",
                Remarks = "Subcontractor worker issued spare Class-E hard hat at Gate 3 checkpoint before resuming shift.",
                ResolvedAt = now.AddHours(-2).AddMinutes(-48)
            }
        };

        var resolved2 = new SafetyAlert
        {
            ExternalEventId = "DEMO-20261211-064219",
            CameraId = "CAM-05-WELDING",
            ZoneName = "Steel Fabrication Bay 2",
            ViolationType = "Missing Protective Welding Visor & Gloves",
            ConfidenceScore = 0.92,
            SnapshotVideoPath = CreateDemoEvidence("clip_cam05_weld_0642.demo"),
            DetectedAt = now.AddHours(-4).AddMinutes(-10),
            Status = AlertStatus.Resolved,
            Notification = new AppNotification
            {
                Message = "[CAM-05-WELDING] Missing Protective Welding Visor & Gloves detected in Steel Fabrication Bay 2.",
                IsRead = true,
                CreatedAt = now.AddHours(-4).AddMinutes(-10)
            },
            ActionLog = new IncidentActionLog
            {
                OfficerName = "Safety Officer D. Mendoza",
                ActionTaken = "Halted Zone Operations / Verbal Warning",
                Remarks = "Temporarily paused arc welding until full face shield and heat-resistant gauntlets were equipped.",
                ResolvedAt = now.AddHours(-3).AddMinutes(-55)
            }
        };

        db.SafetyAlerts.AddRange(alert1, alert2, alert3, alert4, resolved1, resolved2);
        await db.SaveChangesAsync();
    }
}