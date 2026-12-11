using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly AlertService _alertService;
    private int _simIndex;

    [ObservableProperty] private ObservableObject _currentPage;
    [ObservableProperty] private int _unreadNotificationsCount;
    [ObservableProperty] private string _bannerMessage = string.Empty;
    [ObservableProperty] private bool _isBannerError;
    [ObservableProperty] private string _activeNav = "Dashboard";
    [ObservableProperty] private bool _isDashboardActive = true;
    [ObservableProperty] private bool _isNotificationsActive;
    [ObservableProperty] private bool _isHistoryActive;
    [ObservableProperty] private bool _isSettingsActive;

    public DashboardViewModel DashboardVM { get; }
    public NotificationsViewModel NotificationsVM { get; }
    public ActionHistoryViewModel ActionHistoryVM { get; }
    public SettingsViewModel SettingsVM { get; }

    public MainViewModel(AlertService alertService)
    {
        _alertService = alertService;

        DashboardVM = new DashboardViewModel(alertService, RefreshAllAsync);
        NotificationsVM = new NotificationsViewModel(alertService, OpenAlertFromNotificationAsync);
        ActionHistoryVM = new ActionHistoryViewModel(alertService);
        SettingsVM = new SettingsViewModel(alertService, RefreshAllAsync);

        _currentPage = DashboardVM;
        _ = RefreshAllAsync();
    }


    [RelayCommand]
    private async Task NavigateDashboardAsync()
    {
        try
        {
            SetActiveNavigation("Dashboard");
            CurrentPage = DashboardVM;
            await DashboardVM.LoadAsync();
        }
        catch (Exception ex)
        {
            IsBannerError = true;
            BannerMessage = $"Navigation error: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NavigateNotificationsAsync()
    {
        try
        {
            SetActiveNavigation("Notifications");
            CurrentPage = NotificationsVM;
            await NotificationsVM.LoadAsync();
        }
        catch (Exception ex)
        {
            IsBannerError = true;
            BannerMessage = $"Notifications error: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NavigateHistoryAsync()
    {
        try
        {
            SetActiveNavigation("History");
            CurrentPage = ActionHistoryVM;
            await ActionHistoryVM.LoadAsync();
        }
        catch (Exception ex)
        {
            IsBannerError = true;
            BannerMessage = $"History error: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NavigateSettingsAsync()
    {
        try
        {
            SetActiveNavigation("Settings");
            CurrentPage = SettingsVM;
            await SettingsVM.LoadAsync();
        }
        catch (Exception ex)
        {
            IsBannerError = true;
            BannerMessage = $"Settings error: {ex.InnerException?.Message ?? ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SimulateIncomingCvAlertAsync()
    {
        try
        {
            var settings = await _alertService.GetSettingsAsync();
            Directory.CreateDirectory(settings.VideoStorageDirectory);

            var demoEvidence = Path.Combine(
                settings.VideoStorageDirectory,
                $"demo-evidence-{DateTime.Now:yyyyMMdd-HHmmssfff}.demo");
            await File.WriteAllTextAsync(demoEvidence, "SiteGuard demo evidence placeholder. No recorded footage.");

            var scenarios = new[]
            {
                ("CAM-02-SCAFFOLD", "East Wing Scaffolding", "Missing Safety Harness & Hard Hat", 0.94),
                ("CAM-05-CRANE", "Tower Crane Swing Perimeter", "Unauthorized Entry in Red Hazard Zone", 0.89),
                ("CAM-01-EXCAVATION", "North Trench Pit B", "No High-Visibility Vest Detected", 0.86)
            };

            var pick = scenarios[_simIndex++ % scenarios.Length];

            var alert = new SafetyAlert
            {
                ExternalEventId = $"DEMO-{DateTime.Now:yyyyMMdd-HHmmssfff}",
                CameraId = pick.Item1,
                ZoneName = pick.Item2,
                ViolationType = pick.Item3,
                ConfidenceScore = pick.Item4,
                SnapshotVideoPath = demoEvidence,
                DetectedAt = DateTime.Now
            };

            var result = await _alertService.IngestCvAlertAsync(alert);
            IsBannerError = !result.Success;
            BannerMessage = result.Message;
            await RefreshAllAsync();
        }
        catch (Exception ex)
        {
            IsBannerError = true;
            BannerMessage = $"Simulation failed: {ex.InnerException?.Message ?? ex.Message}";
        }
    }



    [RelayCommand]
    private void DismissBanner() => BannerMessage = string.Empty;



    private async Task OpenAlertFromNotificationAsync(SafetyAlert alert)
    {
        SetActiveNavigation("Dashboard");
        CurrentPage = DashboardVM;
        await DashboardVM.LoadAsync();

        var freshAlert = DashboardVM.PendingAlerts.FirstOrDefault(a => a.Id == alert.Id);
        if (freshAlert != null)
        {
            DashboardVM.OpenAlertModal(freshAlert);
        }
        else
        {
            IsBannerError = false;
            BannerMessage = $"Alert {alert.ExternalEventId} has already been resolved and archived in Action History.";
        }
        await RefreshAllAsync();
    }

    private void SetActiveNavigation(string activeNav)
    {
        ActiveNav = activeNav;
        IsDashboardActive = activeNav == "Dashboard";
        IsNotificationsActive = activeNav == "Notifications";
        IsHistoryActive = activeNav == "History";
        IsSettingsActive = activeNav == "Settings";
    }

    public async Task RefreshAllAsync()
    {
        await DashboardVM.LoadAsync();
        await NotificationsVM.LoadAsync();
        await ActionHistoryVM.LoadAsync();
        UnreadNotificationsCount = NotificationsVM.Notifications.Count(n => !n.IsRead);
    }
}