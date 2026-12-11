using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IAlertService _alertService;
    private readonly Func<Task>? _onSavedCallback;

    [ObservableProperty] private string _videoStorageDirectory = string.Empty;
    [ObservableProperty] private string _activeOfficerName = string.Empty;
    [ObservableProperty] private double _minConfidenceThreshold = 0.75;
    [ObservableProperty] private string _saveStatus = string.Empty;
    [ObservableProperty] private bool _isError;

    public SettingsViewModel(IAlertService alertService, Func<Task>? onSavedCallback = null)
    {
        _alertService = alertService;
        _onSavedCallback = onSavedCallback;
    }

    public async Task LoadAsync()
    {
        var s = await _alertService.GetSettingsAsync();
        VideoStorageDirectory = s.VideoStorageDirectory;
        ActiveOfficerName = s.ActiveOfficerName;
        MinConfidenceThreshold = s.MinConfidenceThreshold;
        SaveStatus = string.Empty;
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var res = await _alertService.UpdateSettingsAsync(new AppSetting
        {
            VideoStorageDirectory = VideoStorageDirectory,
            ActiveOfficerName = ActiveOfficerName,
            MinConfidenceThreshold = Math.Round(MinConfidenceThreshold, 2)
        });

        IsError = !res.Success;
        SaveStatus = res.Message;

        if (res.Success && _onSavedCallback != null)
            await _onSavedCallback();
    }
}
