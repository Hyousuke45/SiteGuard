App.axaml

<Application xmlns="https://github.com/avaloniaui"
			 xmlns:themes="using:Avalonia.Themes.Fluent"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             x:Class="SiteGuard.Desktop.App"
             xmlns:local="using:SiteGuard.Desktop"
             RequestedThemeVariant="Default">
             <!-- "Default" ThemeVariant follows system theme variant. "Dark" or "Light" are other available options. -->

    <Application.DataTemplates>
        <local:ViewLocator />
    </Application.DataTemplates>

	<Application.Styles>
		<themes:FluentTheme />
		<StyleInclude Source="avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml"/>
	</Application.Styles>
</Application>




App.axaml.cs

using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiteGuard.Application.Interfaces;
using SiteGuard.Application.Services;
using SiteGuard.Desktop.ViewModels;
using SiteGuard.Desktop.Views;
using SiteGuard.Infrastructure.Persistence;

namespace SiteGuard.Desktop;

public partial class App : Avalonia.Application
{
    public IServiceProvider? Services { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();

        string dbFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SiteGuardCV");
        Directory.CreateDirectory(dbFolder);
        string dbPath = Path.Combine(dbFolder, "siteguard.db");

        services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={dbPath}"));
        services.AddScoped<IAlertRepository, AlertRepository>();
        services.AddScoped<AlertService>();
        services.AddTransient<MainViewModel>();

        Services = services.BuildServiceProvider();

        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.Migrate();
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainViewModel>()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}


MainWindow.axaml

<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:vm="using:SiteGuard.Desktop.ViewModels"
        x:Class="SiteGuard.Desktop.Views.MainWindow"
        x:DataType="vm:MainViewModel"
        Title="SiteGuard CV — Construction PPE &amp; Hazard Monitor"
        Width="1200" Height="760"
        WindowStartupLocation="CenterScreen">

	<Grid ColumnDefinitions="240, *">
		<!-- Left Sidebar -->
		<Border Grid.Column="0" Background="#1E293B" Padding="16">
			<DockPanel LastChildFill="False">
				<StackPanel DockPanel.Dock="Top" Spacing="6" Margin="0,0,0,24">
					<TextBlock Text="SITEGUARD CV" FontSize="20" FontWeight="Bold" Foreground="#F8FAFC"/>
					<TextBlock Text="Safety Monitoring Assistant" FontSize="12" Foreground="#94A3B8"/>
				</StackPanel>

				<StackPanel DockPanel.Dock="Top" Spacing="8">
					<Button Content="Dashboard (Active Alerts)" Command="{Binding NavigateDashboardCommand}"
                            HorizontalAlignment="Stretch" Padding="12,10"/>

					<Button Command="{Binding NavigateNotificationsCommand}"
                            HorizontalAlignment="Stretch" Padding="12,10">
						<StackPanel Orientation="Horizontal" Spacing="8">
							<TextBlock Text="Notifications"/>
							<Border Background="#EF4444" CornerRadius="10" Padding="6,1"
                                    IsVisible="{Binding UnreadNotificationsCount}">
								<TextBlock Text="{Binding UnreadNotificationsCount}" Foreground="White" FontSize="11" FontWeight="Bold"/>
							</Border>
						</StackPanel>
					</Button>

					<Button Content="Action History" Command="{Binding NavigateHistoryCommand}"
                            HorizontalAlignment="Stretch" Padding="12,10"/>

					<Button Content="Settings" Command="{Binding NavigateSettingsCommand}"
                            HorizontalAlignment="Stretch" Padding="12,10"/>
				</StackPanel>

				<!-- Bottom Demo Trigger -->
				<StackPanel DockPanel.Dock="Bottom" Spacing="8">
					<Separator Background="#334155"/>
					<TextBlock Text="CV Input Simulator (Demo)" FontSize="11" Foreground="#94A3B8"/>
					<Button Content="+ Simulate CV Alert"
                            Command="{Binding SimulateIncomingCvAlertCommand}"
                            Background="#D97706" Foreground="White" FontWeight="SemiBold"
                            HorizontalAlignment="Stretch" Padding="10"/>
				</StackPanel>
			</DockPanel>
		</Border>

		<!-- Main Content Area -->
		<Grid Grid.Column="1" RowDefinitions="Auto, *" Background="#F1F5F9">
			<Border Grid.Row="0" Background="#DBEAFE" Padding="12,8"
                    IsVisible="{Binding BannerMessage, Converter={x:Static StringConverters.IsNotNullOrEmpty}}">
				<TextBlock Text="{Binding BannerMessage}" Foreground="#1E40AF" FontWeight="SemiBold"/>
			</Border>

			<ContentControl Grid.Row="1" Content="{Binding CurrentPage}" Margin="20"/>
		</Grid>
	</Grid>
</Window>

MainWindow.axaml.cs

using Avalonia.Controls;

namespace SiteGuard.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}



DashboardView.axaml

<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:SiteGuard.Desktop.ViewModels"
             xmlns:dg="using:Avalonia.Controls"
             xmlns:vlc="using:LibVLCSharp.Avalonia"
             x:Class="SiteGuard.Desktop.Views.DashboardView"
             x:DataType="vm:DashboardViewModel">

    <Grid>
        <!-- Main Active Alerts List -->
        <DockPanel>
            <StackPanel DockPanel.Dock="Top" Margin="0,0,0,16">
                <TextBlock Text="Active Safety Alerts" FontSize="24" FontWeight="Bold" Foreground="#0F172A"/>
                <TextBlock Text="Click an alert to review the CV snapshot video and log authorized action."
                           Foreground="#475569"/>
            </StackPanel>

            <dg:DataGrid ItemsSource="{Binding PendingAlerts}"
                         SelectedItem="{Binding SelectedAlert}"
                         AutoGenerateColumns="False"
                         IsReadOnly="True"
                         GridLinesVisibility="Horizontal"
                         Background="White"
                         DoubleTapped="OnAlertRowDoubleTapped">
                <dg:DataGrid.Columns>
                    <dg:DataGridTextColumn Header="Event ID" Binding="{Binding ExternalEventId}" Width="160"/>
                    <dg:DataGridTextColumn Header="Violation" Binding="{Binding ViolationType}" Width="*"/>
                    <dg:DataGridTextColumn Header="Zone" Binding="{Binding ZoneName}" Width="180"/>
                    <dg:DataGridTextColumn Header="Camera" Binding="{Binding CameraId}" Width="140"/>
                    <dg:DataGridTextColumn Header="Confidence" Binding="{Binding ConfidenceScore, StringFormat={}{0:P0}}" Width="100"/>
                    <dg:DataGridTextColumn Header="Detected At" Binding="{Binding DetectedAt, StringFormat={}{0:MMM dd HH:mm:ss}}" Width="150"/>
                    <dg:DataGridTemplateColumn Header="Action" Width="130">
                        <dg:DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <Button Content="Inspect Video"
                                        Command="{Binding $parent[UserControl].((vm:DashboardViewModel)DataContext).OpenAlertModalCommand}"
                                        CommandParameter="{Binding}"
                                        Margin="4"/>
                            </DataTemplate>
                        </dg:DataGridTemplateColumn.CellTemplate>
                    </dg:DataGridTemplateColumn>
                </dg:DataGrid.Columns>
            </dg:DataGrid>
        </DockPanel>

        <!-- MODAL OVERLAY: Video Playback + Officer Resolution -->
        <Border Background="#80000000" IsVisible="{Binding IsModalOpen}" ZIndex="10">
            <Border Background="White" CornerRadius="10" Width="820" MaxHeight="660"
                    Padding="24" HorizontalAlignment="Center" VerticalAlignment="Center"
                    BoxShadow="0 10 30 0 #40000000">
                <Grid RowDefinitions="Auto, *, Auto" ColumnDefinitions="1.2*, 1*" ColumnSpacing="20">

                    <!-- Modal Header -->
                    <DockPanel Grid.Row="0" Grid.ColumnSpan="2" Margin="0,0,0,16">
                        <StackPanel>
                            <TextBlock Text="{Binding SelectedAlert.ViolationType}" FontSize="20" FontWeight="Bold" Foreground="#B91C1C"/>
                            <TextBlock Foreground="#475569">
                                <Run Text="Camera: "/><Run Text="{Binding SelectedAlert.CameraId}"/>
                                <Run Text="  |  Zone: "/><Run Text="{Binding SelectedAlert.ZoneName}"/>
                            </TextBlock>
                        </StackPanel>
                        <Button Content="✕" DockPanel.Dock="Right" Command="{Binding CloseModalCommand}" HorizontalAlignment="Right"/>
                    </DockPanel>

                    <!-- Left Column: Snapshot Video Player -->
                    <Border Grid.Row="1" Grid.Column="0" Background="#0F172A" CornerRadius="6" Padding="8">
                        <DockPanel>
                            <TextBlock DockPanel.Dock="Bottom" Text="{Binding SelectedAlert.SnapshotVideoPath}"
                                       Foreground="#94A3B8" FontSize="11" TextTrimming="CharacterEllipsis" Margin="0,6,0,0"/>
                            <vlc:VideoView x:Name="AlertVideoPlayer" MinHeight="260"/>
                        </DockPanel>
                    </Border>

                    <!-- Right Column: Authorized Action Form -->
                    <StackPanel Grid.Row="1" Grid.Column="1" Spacing="12">
                        <TextBlock Text="Authorized Officer Action" FontSize="16" FontWeight="Bold"/>

                        <StackPanel Spacing="4">
                            <TextBlock Text="Safety Officer Name" FontSize="12" FontWeight="SemiBold"/>
                            <TextBox Text="{Binding OfficerName}"/>
                        </StackPanel>

                        <StackPanel Spacing="4">
                            <TextBlock Text="Enforcement Action" FontSize="12" FontWeight="SemiBold"/>
                            <ComboBox ItemsSource="{Binding AvailableActions}"
                                      SelectedItem="{Binding SelectedAction}"
                                      HorizontalAlignment="Stretch"/>
                        </StackPanel>

                        <StackPanel Spacing="4">
                            <TextBlock Text="Incident Remarks / Notes (Required)" FontSize="12" FontWeight="SemiBold"/>
                            <TextBox Text="{Binding Remarks}" AcceptsReturn="True" Height="90"
                                    PlaceholderText="Describe worker compliance, PPE issued, or area cleared..."/>
                        </StackPanel>

                        <TextBlock Text="{Binding ModalFeedback}" Foreground="#DC2626" TextWrapping="Wrap" FontSize="12"/>
                    </StackPanel>

                    <!-- Modal Footer -->
                    <StackPanel Grid.Row="2" Grid.ColumnSpan="2" Orientation="Horizontal"
                                HorizontalAlignment="Right" Spacing="10" Margin="0,16,0,0">
                        <Button Content="Cancel" Command="{Binding CloseModalCommand}" Padding="16,8"/>
                        <Button Content="Confirm &amp; Move to Action History"
                                Command="{Binding SubmitResolutionCommand}"
                                Background="#16A34A" Foreground="White" FontWeight="Bold" Padding="16,8"/>
                    </StackPanel>
                </Grid>
            </Border>
        </Border>
    </Grid>
</UserControl>




DashboardView.axaml.cs

using System;
using System.ComponentModel;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using LibVLCSharp.Shared;
using SiteGuard.Desktop.ViewModels;

namespace SiteGuard.Desktop.Views;

public partial class DashboardView : UserControl
{
    private LibVLC? _libVlc;
    private MediaPlayer? _mediaPlayer;

    public DashboardView()
    {
        InitializeComponent();
        Core.Initialize();
        _libVlc = new LibVLC();
        _mediaPlayer = new MediaPlayer(_libVlc);
        AlertVideoPlayer.MediaPlayer = _mediaPlayer;

        DataContextChanged += (_, _) =>
        {
            if (DataContext is DashboardViewModel vm)
                vm.PropertyChanged += OnViewModelPropertyChanged;
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not DashboardViewModel vm) return;

        if (e.PropertyName == nameof(DashboardViewModel.IsModalOpen))
        {
            if (vm.IsModalOpen && vm.SelectedAlert != null && File.Exists(vm.SelectedAlert.SnapshotVideoPath))
            {
                using var media = new Media(_libVlc!, new Uri(Path.GetFullPath(vm.SelectedAlert.SnapshotVideoPath)));
                _mediaPlayer?.Play(media);
            }
            else
            {
                _mediaPlayer?.Stop();
            }
        }
    }

    private void OnAlertRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm && vm.SelectedAlert != null)
            vm.OpenAlertModal(vm.SelectedAlert);
    }
}



MainViewModel.cs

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

    [ObservableProperty] private ObservableObject _currentPage;
    [ObservableProperty] private int _unreadNotificationsCount;
    [ObservableProperty] private string _bannerMessage = string.Empty;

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
        SettingsVM = new SettingsViewModel(alertService);

        _currentPage = DashboardVM;
        _ = RefreshAllAsync();
    }

    [RelayCommand]
    private async Task NavigateDashboardAsync()
    {
        CurrentPage = DashboardVM;
        await DashboardVM.LoadAsync();
    }

    [RelayCommand]
    private async Task NavigateNotificationsAsync()
    {
        CurrentPage = NotificationsVM;
        await NotificationsVM.LoadAsync();
    }

    [RelayCommand]
    private async Task NavigateHistoryAsync()
    {
        CurrentPage = ActionHistoryVM;
        await ActionHistoryVM.LoadAsync();
    }

    [RelayCommand]
    private async Task NavigateSettingsAsync()
    {
        CurrentPage = SettingsVM;
        await SettingsVM.LoadAsync();
    }

    [RelayCommand]
    private async Task SimulateIncomingCvAlertAsync()
    {
        var settings = await _alertService.GetSettingsAsync();
        Directory.CreateDirectory(settings.VideoStorageDirectory);

        var sampleVideo = Directory.GetFiles(settings.VideoStorageDirectory, "*.mp4").FirstOrDefault()
                          ?? Path.Combine(settings.VideoStorageDirectory, "sample_ppe_violation.mp4");

        if (!File.Exists(sampleVideo))
            await File.WriteAllTextAsync(sampleVideo, "DUMMY_VIDEO_BYTES_FOR_TEST");

        var alert = new SafetyAlert
        {
            ExternalEventId = $"CV-{DateTime.Now:yyyyMMdd-HHmmss}",
            CameraId = "CAM-02-SCAFFOLD",
            ZoneName = "East Wing Scaffolding",
            ViolationType = "Missing Safety Harness & Hard Hat",
            ConfidenceScore = 0.93,
            SnapshotVideoPath = sampleVideo,
            DetectedAt = DateTime.Now
        };

        var result = await _alertService.IngestCvAlertAsync(alert);
        BannerMessage = result.Message;
        await RefreshAllAsync();
    }

    private async Task OpenAlertFromNotificationAsync(SafetyAlert alert)
    {
        CurrentPage = DashboardVM;
        await DashboardVM.LoadAsync();
        DashboardVM.OpenAlertModal(alert);
    }

    public async Task RefreshAllAsync()
    {
        await DashboardVM.LoadAsync();
        await NotificationsVM.LoadAsync();
        await ActionHistoryVM.LoadAsync();
        UnreadNotificationsCount = NotificationsVM.Notifications.Count(n => !n.IsRead);
    }
}


DashboardViewModel.cs










NotificationsViewModel.cs

using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class NotificationsViewModel : ObservableObject
{
    private readonly AlertService _alertService;
    private readonly Func<SafetyAlert, Task> _openAlertCallback;

    public ObservableCollection<AppNotification> Notifications { get; } = new();

    public NotificationsViewModel(AlertService alertService, Func<SafetyAlert, Task> openAlertCallback)
    {
        _alertService = alertService;
        _openAlertCallback = openAlertCallback;
    }

    public async Task LoadAsync()
    {
        Notifications.Clear();
        foreach (var n in await _alertService.GetNotificationsAsync())
            Notifications.Add(n);
    }

    [RelayCommand]
    private async Task InspectNotificationAsync(AppNotification? notif)
    {
        if (notif == null) return;
        await _alertService.MarkNotificationReadAsync(notif.Id);
        await _openAlertCallback(notif.SafetyAlert);
    }
}


ActionHistoryViewModel.cs

using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class ActionHistoryViewModel : ObservableObject
{
    private readonly AlertService _alertService;
    public ObservableCollection<IncidentActionLog> HistoryLogs { get; } = new();

    public ActionHistoryViewModel(AlertService alertService) => _alertService = alertService;

    public async Task LoadAsync()
    {
        HistoryLogs.Clear();
        foreach (var log in await _alertService.GetActionHistoryAsync())
            HistoryLogs.Add(log);
    }
}




SettingsViewModel.cs

using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly AlertService _alertService;

    [ObservableProperty] private string _videoStorageDirectory = string.Empty;
    [ObservableProperty] private string _activeOfficerName = string.Empty;
    [ObservableProperty] private double _minConfidenceThreshold = 0.75;
    [ObservableProperty] private string _saveStatus = string.Empty;

    public SettingsViewModel(AlertService alertService) => _alertService = alertService;

    public async Task LoadAsync()
    {
        var s = await _alertService.GetSettingsAsync();
        VideoStorageDirectory = s.VideoStorageDirectory;
        ActiveOfficerName = s.ActiveOfficerName;
        MinConfidenceThreshold = s.MinConfidenceThreshold;
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _alertService.UpdateSettingsAsync(new AppSetting
        {
            VideoStorageDirectory = VideoStorageDirectory,
            ActiveOfficerName = ActiveOfficerName,
            MinConfidenceThreshold = MinConfidenceThreshold
        });
        SaveStatus = "Settings saved successfully.";
    }
}



AlertService.cs

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Application.Services;

public record ServiceResult(bool Success, string Message);

public class AlertService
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
    public Task UpdateSettingsAsync(AppSetting updated) => _repo.UpdateSettingsAsync(updated);
    public Task MarkNotificationReadAsync(int notificationId) => _repo.MarkNotificationReadAsync(notificationId);

    // WORKFLOW 1: Receive & Validate CV Alert + Video Path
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
            return new ServiceResult(false, "Alert no longer exists.");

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
            return new ServiceResult(true, $"Incident #{alert.Id} resolved and moved to Action History.");
        }
        catch (Exception ex)
        {
            return new ServiceResult(false, $"Transaction failed and rolled back: {ex.Message}");
        }
    }
}


AlertRepository.cs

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

    public Task<AppSetting> GetSettingsAsync() =>
        _db.Settings.FirstAsync(s => s.Id == 1);

    public async Task UpdateSettingsAsync(AppSetting updated)
    {
        var existing = await GetSettingsAsync();
        existing.VideoStorageDirectory = updated.VideoStorageDirectory;
        existing.ActiveOfficerName = updated.ActiveOfficerName;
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
        if (notif != null)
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
            _db.SafetyAlerts.Update(alert);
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

