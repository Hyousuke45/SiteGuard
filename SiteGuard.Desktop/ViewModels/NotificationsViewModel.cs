using System;
using System.Collections.ObjectModel;
using System.Linq;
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
    [ObservableProperty] private int _unreadCount;
    [ObservableProperty] private bool _hasNoNotifications;

    public NotificationsViewModel(AlertService alertService, Func<SafetyAlert, Task> openAlertCallback)
    {
        _alertService = alertService;
        _openAlertCallback = openAlertCallback;
    }

    public async Task LoadAsync()
    {
        Notifications.Clear();
        var list = await _alertService.GetNotificationsAsync();
        foreach (var n in list)
            Notifications.Add(n);

        UnreadCount = Notifications.Count(n => !n.IsRead);
        HasNoNotifications = Notifications.Count == 0;
    }

    [RelayCommand]
    private async Task InspectNotificationAsync(AppNotification? notif)
    {
        if (notif == null) return;
        await _alertService.MarkNotificationReadAsync(notif.Id);
        await _openAlertCallback(notif.SafetyAlert);
    }

    [RelayCommand]
    private async Task MarkAllReadAsync()
    {
        foreach (var n in Notifications.Where(x => !x.IsRead).ToList())
            await _alertService.MarkNotificationReadAsync(n.Id);

        await LoadAsync();
    }
}