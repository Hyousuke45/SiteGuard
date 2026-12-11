using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class NotificationsViewModel : ObservableObject
{
    private readonly IAlertService _alertService;
    private readonly Func<SafetyAlert, Task> _openAlertCallback;
    private readonly Action<string> _showError;

    public ObservableCollection<AppNotification> Notifications { get; } = new();
    [ObservableProperty] private int _unreadCount;
    [ObservableProperty] private bool _hasNoNotifications;

    public NotificationsViewModel(IAlertService alertService, Func<SafetyAlert, Task> openAlertCallback, Action<string> showError)
    {
        _alertService = alertService;
        _openAlertCallback = openAlertCallback;
        _showError = showError;
    }

    public async Task LoadAsync()
    {
        var list = await _alertService.GetNotificationsAsync();
        Notifications.Clear();
        foreach (var n in list)
            Notifications.Add(n);

        UnreadCount = Notifications.Count(n => !n.IsRead);
        HasNoNotifications = Notifications.Count == 0;
    }

    [RelayCommand]
    private async Task InspectNotificationAsync(AppNotification? notif)
    {
        if (notif == null) return;
        try
        {
            await _alertService.MarkNotificationReadAsync(notif.Id);
            await LoadAsync();
            await _openAlertCallback(notif.SafetyAlert);
        }
        catch (Exception ex)
        {
            _showError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task MarkAllReadAsync()
    {
        try
        {
            await _alertService.MarkAllNotificationsReadAsync();
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _showError(ex.Message);
        }
    }
}
