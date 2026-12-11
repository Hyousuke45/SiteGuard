using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SiteGuard.Application.Services;
using SiteGuard.Domain.Entities;

namespace SiteGuard.Desktop.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
	private readonly AlertService _alertService;
	private readonly Func<Task> _refreshGlobalCallback;
	private List<SafetyAlert> _allPendingAlerts = new();

	public ObservableCollection<SafetyAlert> PendingAlerts { get; } = new();

	public ObservableCollection<string> AvailableActions { get; } = new()
	{
		"Issued PPE & Verified Compliance",
		"Cleared Worker from Hazard Zone",
		"Halted Zone Operations / Verbal Warning",
		"Escalated to Site Safety Supervisor",
		"False Positive / CV Misdetection"
	};

	[ObservableProperty] private SafetyAlert? _selectedAlert;
	[ObservableProperty] private bool _isModalOpen;
	[ObservableProperty] private string _officerName = string.Empty;
	[ObservableProperty] private string _selectedAction = "Issued PPE & Verified Compliance";
	[ObservableProperty] private string _remarks = string.Empty;
	[ObservableProperty] private string _modalFeedback = string.Empty;
	[ObservableProperty] private string _searchQuery = string.Empty;

	// KPI Summary Properties
	[ObservableProperty] private int _activeAlertsCount;
	[ObservableProperty] private int _resolvedTodayCount;
	[ObservableProperty] private string _topViolationZone = "None";
	[ObservableProperty] private bool _hasRealVideoStream;

	public DashboardViewModel(AlertService alertService, Func<Task> refreshGlobalCallback)
	{
		_alertService = alertService;
		_refreshGlobalCallback = refreshGlobalCallback;
	}

	partial void OnSearchQueryChanged(string value) => ApplyFilter();

	public async Task LoadAsync()
	{
		_allPendingAlerts = await _alertService.GetPendingAlertsAsync();
		var history = await _alertService.GetActionHistoryAsync();
		var settings = await _alertService.GetSettingsAsync();

		if (string.IsNullOrWhiteSpace(OfficerName))
			OfficerName = settings.ActiveOfficerName;

		ActiveAlertsCount = _allPendingAlerts.Count;
		ResolvedTodayCount = history.Count(h => h.ResolvedAt.Date == DateTime.Today);
		TopViolationZone = _allPendingAlerts
			.GroupBy(a => a.ZoneName)
			.OrderByDescending(g => g.Count())
			.Select(g => g.Key)
			.FirstOrDefault() ?? "All Zones Clear";

		ApplyFilter();
	}

	private void ApplyFilter()
	{
		PendingAlerts.Clear();
		var query = SearchQuery?.Trim() ?? string.Empty;

		var filtered = string.IsNullOrEmpty(query)
			? _allPendingAlerts
			: _allPendingAlerts.Where(a =>
				a.ExternalEventId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.ViolationType.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.ZoneName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.CameraId.Contains(query, StringComparison.OrdinalIgnoreCase));

		foreach (var item in filtered)
			PendingAlerts.Add(item);
	}

	[RelayCommand]
	public void OpenAlertModal(SafetyAlert? alert)
	{
		if (alert == null) return;

		SelectedAlert = alert;
		SelectedAction = AvailableActions[0];
		Remarks = string.Empty;
		ModalFeedback = string.Empty;

		// Check if file exists and is larger than dummy placeholder text (> 1 KB)
		HasRealVideoStream = File.Exists(alert.SnapshotVideoPath) &&
							 new FileInfo(alert.SnapshotVideoPath).Length > 1024;

		IsModalOpen = true;
	}

	[RelayCommand]
	private void CloseModal()
	{
		IsModalOpen = false;
		ModalFeedback = string.Empty;
	}

	[RelayCommand]
	private async Task SubmitResolutionAsync()
	{
		if (SelectedAlert == null) return;

		bool isFalsePositive = SelectedAction.StartsWith("False Positive", StringComparison.OrdinalIgnoreCase);

		var result = await _alertService.ResolveAlertTransactionAsync(
			SelectedAlert.Id,
			OfficerName,
			SelectedAction,
			Remarks,
			isFalsePositive);

		if (!result.Success)
		{
			ModalFeedback = result.Message;
			return;
		}

		IsModalOpen = false;
		await _refreshGlobalCallback();
	}
}