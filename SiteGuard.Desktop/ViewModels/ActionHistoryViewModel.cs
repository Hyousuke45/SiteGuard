using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using SiteGuard.Application.Interfaces;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class ActionHistoryViewModel : ObservableObject
{
    private readonly IAlertService _alertService;
    private List<IncidentActionLog> _allLogs = new();

    public ObservableCollection<IncidentActionLog> HistoryLogs { get; } = new();
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private int _totalResolvedCount;
    [ObservableProperty] private bool _hasNoHistory;

    public ActionHistoryViewModel(IAlertService alertService) => _alertService = alertService;

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    public async Task LoadAsync()
    {
        _allLogs = await _alertService.GetActionHistoryAsync();
        TotalResolvedCount = _allLogs.Count;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        HistoryLogs.Clear();
        var query = SearchQuery?.Trim() ?? string.Empty;

        var filtered = string.IsNullOrEmpty(query)
            ? _allLogs
            : _allLogs.Where(l =>
                l.OfficerName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                l.ActionTaken.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                l.Remarks.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (l.SafetyAlert?.ExternalEventId.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (l.SafetyAlert?.ZoneName.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));

        foreach (var log in filtered)
            HistoryLogs.Add(log);

        HasNoHistory = HistoryLogs.Count == 0;
    }
}
