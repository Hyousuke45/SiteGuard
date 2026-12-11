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

public enum DemoIncidentGroup
{
	Ppe,
	HazardZone,
	FallProtection,
	WeldingSafety
}

public sealed class AlertCardViewModel
{
	public SafetyAlert Alert { get; }
	public bool IsDemoEvidence { get; }
	public bool HasVideoEvidence { get; }
	public DemoIncidentGroup Group { get; }
	public string GroupLabel => Group switch
	{
		DemoIncidentGroup.HazardZone => "HAZARD ZONE",
		DemoIncidentGroup.FallProtection => "FALL PROTECTION",
		DemoIncidentGroup.WeldingSafety => "WELDING SAFETY",
		_ => "PPE COMPLIANCE"
	};
	public bool IsPpeGroup => Group == DemoIncidentGroup.Ppe;
	public bool IsHazardZoneGroup => Group == DemoIncidentGroup.HazardZone;
	public bool IsFallProtectionGroup => Group == DemoIncidentGroup.FallProtection;
	public bool IsWeldingSafetyGroup => Group == DemoIncidentGroup.WeldingSafety;

	public AlertCardViewModel(SafetyAlert alert, bool isDemoEvidence, bool hasVideoEvidence)
	{
		Alert = alert;
		IsDemoEvidence = isDemoEvidence;
		HasVideoEvidence = hasVideoEvidence;
		Group = ClassifyIncident(alert.ViolationType);
	}

	private static DemoIncidentGroup ClassifyIncident(string violationType)
	{
		if (violationType.Contains("weld", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("visor", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("glove", StringComparison.OrdinalIgnoreCase))
		{
			return DemoIncidentGroup.WeldingSafety;
		}

		if (violationType.Contains("harness", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("fall", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("edge", StringComparison.OrdinalIgnoreCase))
		{
			return DemoIncidentGroup.FallProtection;
		}

		if (violationType.Contains("hazard", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("perimeter", StringComparison.OrdinalIgnoreCase) ||
			violationType.Contains("unauthorized", StringComparison.OrdinalIgnoreCase))
		{
			return DemoIncidentGroup.HazardZone;
		}

		return DemoIncidentGroup.Ppe;
	}
}

public partial class DashboardViewModel : ObservableObject
{
	private readonly AlertService _alertService;
	private readonly Func<Task> _refreshGlobalCallback;
	private List<SafetyAlert> _allPendingAlerts = new();

	public ObservableCollection<SafetyAlert> PendingAlerts { get; } = new();
	public ObservableCollection<AlertCardViewModel> PendingAlertCards { get; } = new();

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
	[ObservableProperty] private bool _hasDemoEvidence;
	[ObservableProperty] private bool _hasNoEvidence;
	[ObservableProperty] private bool _hasNoPendingAlerts;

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
		PendingAlertCards.Clear();
		var query = SearchQuery?.Trim() ?? string.Empty;

		var filtered = string.IsNullOrEmpty(query)
			? _allPendingAlerts
			: _allPendingAlerts.Where(a =>
				a.ExternalEventId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.ViolationType.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.ZoneName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
				a.CameraId.Contains(query, StringComparison.OrdinalIgnoreCase));

		foreach (var item in filtered)
		{
			PendingAlerts.Add(item);
			var isDemoEvidence = IsDemoEvidenceFile(item);
			var hasVideoEvidence = !isDemoEvidence &&
				File.Exists(item.SnapshotVideoPath) &&
				Path.GetExtension(item.SnapshotVideoPath).Equals(".mp4", StringComparison.OrdinalIgnoreCase) &&
				new FileInfo(item.SnapshotVideoPath).Length > 1024;
			PendingAlertCards.Add(new AlertCardViewModel(item, isDemoEvidence, hasVideoEvidence));
		}

		HasNoPendingAlerts = PendingAlerts.Count == 0;
	}

	[RelayCommand]
	public void OpenAlertModal(SafetyAlert? alert)
	{
		if (alert == null) return;

		SelectedAlert = alert;
		SelectedAction = AvailableActions[0];
		Remarks = string.Empty;
		ModalFeedback = string.Empty;

		HasDemoEvidence = IsDemoEvidenceFile(alert);
		HasRealVideoStream = !HasDemoEvidence &&
						 File.Exists(alert.SnapshotVideoPath) &&
						 Path.GetExtension(alert.SnapshotVideoPath).Equals(".mp4", StringComparison.OrdinalIgnoreCase) &&
						 new FileInfo(alert.SnapshotVideoPath).Length > 1024;
		HasNoEvidence = !HasDemoEvidence && !HasRealVideoStream;

		IsModalOpen = true;
	}

	private static bool IsDemoEvidenceFile(SafetyAlert alert)
	{
		if (alert.ExternalEventId.StartsWith("DEMO-", StringComparison.OrdinalIgnoreCase) ||
			Path.GetExtension(alert.SnapshotVideoPath).Equals(".demo", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		var fileName = Path.GetFileName(alert.SnapshotVideoPath);
		var isKnownSeedFile = fileName.StartsWith("clip_cam", StringComparison.OrdinalIgnoreCase);
		var isOldSimulatorFile = fileName.Equals("sample_ppe_violation.mp4", StringComparison.OrdinalIgnoreCase);

		return (isKnownSeedFile || isOldSimulatorFile) &&
			   (!File.Exists(alert.SnapshotVideoPath) || new FileInfo(alert.SnapshotVideoPath).Length <= 1024);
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