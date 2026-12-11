using System;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IAlertService _alertService;
    private int _simIndex;

    [ObservableProperty] private ObservableObject _currentPage;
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

    public MainViewModel(IAlertService alertService)
    {
        _alertService = alertService;

        DashboardVM = new DashboardViewModel(alertService, RefreshAllAsync);
        NotificationsVM = new NotificationsViewModel(alertService, OpenAlertFromNotificationAsync, ShowError);
        ActionHistoryVM = new ActionHistoryViewModel(alertService);
        SettingsVM = new SettingsViewModel(alertService, RefreshAllAsync);

        _currentPage = DashboardVM;
        _ = RefreshAllAsync();
    }


    [RelayCommand]
    private Task NavigateDashboardAsync() => NavigateAsync("Dashboard", DashboardVM, DashboardVM.LoadAsync);

    [RelayCommand]
    private Task NavigateNotificationsAsync() => NavigateAsync("Notifications", NotificationsVM, NotificationsVM.LoadAsync);

    [RelayCommand]
    private Task NavigateHistoryAsync() => NavigateAsync("History", ActionHistoryVM, ActionHistoryVM.LoadAsync);

    [RelayCommand]
    private Task NavigateSettingsAsync() => NavigateAsync("Settings", SettingsVM, SettingsVM.LoadAsync);

    private async Task NavigateAsync(string navigation, ObservableObject page, Func<Task> load)
    {
        SetActiveNavigation(navigation);
        CurrentPage = page;

        try
        {
            await load();
            if (IsBannerError)
                DismissBanner();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task SimulateIncomingCvAlertAsync()
    {
        try
        {
            var settings = await _alertService.GetSettingsAsync();
            var appDataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SiteGuardCV");
            var evidenceDirectory = Path.GetFullPath(settings.VideoStorageDirectory, appDataDirectory);
            if (evidenceDirectory.StartsWith(@"\\", StringComparison.Ordinal))
                throw new IOException("Choose a local snapshot storage directory in Settings.");

            var eventId = $"DEMO-{Guid.NewGuid():N}";
            Directory.CreateDirectory(evidenceDirectory);
            var demoEvidence = Path.Combine(evidenceDirectory, $"{eventId}.demo");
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
                ExternalEventId = eventId,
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
            if (result.Success)
                await RefreshAllAsync();
        }
        catch (Exception ex)
        {
            ShowError($"Simulation failed: {ex.Message}");
        }
    }



    [RelayCommand]
    private void DismissBanner()
    {
        BannerMessage = string.Empty;
        IsBannerError = false;
    }



    private async Task OpenAlertFromNotificationAsync(SafetyAlert alert)
    {
        SetActiveNavigation("Dashboard");
        CurrentPage = DashboardVM;
        await DashboardVM.LoadAsync();

        if (!DashboardVM.OpenPendingAlert(alert.Id))
        {
            IsBannerError = false;
            BannerMessage = $"Alert {alert.ExternalEventId} has already been resolved and archived in Action History.";
        }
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
        try
        {
            await Task.WhenAll(DashboardVM.LoadAsync(), NotificationsVM.LoadAsync(), ActionHistoryVM.LoadAsync());
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void ShowError(string message)
    {
        IsBannerError = true;
        BannerMessage = message;
    }
}
