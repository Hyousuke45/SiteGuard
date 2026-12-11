using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;
using SiteGuard.Infrastructure.Persistence;
using Xunit;

namespace SiteGuard.Tests;

public class AlertWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly AlertService _service;

    public AlertWorkflowTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        var repo = new AlertRepository(_db);
        _service = new AlertService(repo);
    }

    [Fact]
    public async Task Workflow1_ValidCvAlert_CreatesPendingAlertAndUnreadNotification()
    {
        var tempVideo = Path.GetTempFileName();
        try
        {
            var alert = new SafetyAlert
            {
                ExternalEventId = "CV-TEST-001",
                CameraId = "CAM-01",
                ZoneName = "Scaffolding Zone A",
                ViolationType = "Missing Hard Hat",
                ConfidenceScore = 0.92,
                SnapshotVideoPath = tempVideo,
                DetectedAt = DateTime.Now
            };

            var result = await _service.IngestCvAlertAsync(alert);

            Assert.True(result.Success);
            var pending = await _service.GetPendingAlertsAsync();
            var notifs = await _service.GetNotificationsAsync();

            Assert.Single(pending);
            Assert.Single(notifs);
            Assert.False(notifs[0].IsRead);
        }
        finally
        {
            if (File.Exists(tempVideo)) File.Delete(tempVideo);
        }
    }

    [Fact]
    public async Task Workflow1_BelowConfidenceThreshold_RejectsWithoutPersisting()
    {
        var alert = new SafetyAlert
        {
            ExternalEventId = "CV-LOW-002",
            CameraId = "CAM-02",
            ZoneName = "Perimeter Gate",
            ViolationType = "No Vest",
            ConfidenceScore = 0.40, // Default threshold is 0.75
            SnapshotVideoPath = "dummy.mp4"
        };

        var result = await _service.IngestCvAlertAsync(alert, verifyFileExists: false);

        Assert.False(result.Success);
        Assert.Empty(await _service.GetPendingAlertsAsync());
        Assert.Empty(await _service.GetNotificationsAsync());
    }

    [Fact]
    public async Task Workflow2_OptionA_ResolveAlert_AtomicallyUpdatesAlertCreatesLogAndMarksNotifRead()
    {
        var ingest = await _service.IngestCvAlertAsync(new SafetyAlert
        {
            ExternalEventId = "CV-RES-003",
            CameraId = "CAM-03",
            ZoneName = "Crane Radius",
            ViolationType = "Hazard Perimeter Breach",
            ConfidenceScore = 0.95,
            SnapshotVideoPath = "clip.mp4"
        }, verifyFileExists: false);

        Assert.True(ingest.Success);
        var alert = (await _service.GetPendingAlertsAsync())[0];

        var resolve = await _service.ResolveAlertTransactionAsync(
            alert.Id,
            "Officer Santos",
            "Cleared Worker from Hazard Zone",
            "Worker escorted out and briefed on crane swing zone.");

        Assert.True(resolve.Success);
        Assert.Empty(await _service.GetPendingAlertsAsync());

        var history = await _service.GetActionHistoryAsync();
        Assert.Single(history);
        Assert.Equal("Officer Santos", history[0].OfficerName);

        var notifs = await _service.GetNotificationsAsync();
        Assert.True(notifs[0].IsRead);
    }

    [Fact]
    public async Task Workflow2_MissingRemarks_RejectsAndLeavesAlertPendingWithZeroLogs()
    {
        await _service.IngestCvAlertAsync(new SafetyAlert
        {
            ExternalEventId = "CV-VAL-004",
            CameraId = "CAM-04",
            ZoneName = "Excavation Pit",
            ViolationType = "Missing Safety Harness",
            ConfidenceScore = 0.88,
            SnapshotVideoPath = "clip.mp4"
        }, verifyFileExists: false);

        var alert = (await _service.GetPendingAlertsAsync())[0];

        var resolve = await _service.ResolveAlertTransactionAsync(
            alert.Id,
            "Officer Santos",
            "Issued PPE",
            "   "); // Blank remarks

        Assert.False(resolve.Success);
        Assert.Single(await _service.GetPendingAlertsAsync());
        Assert.Empty(await _service.GetActionHistoryAsync());
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}