using System;

namespace SiteGuard.Domain.Entities;

public class IncidentActionLog
{
	public int Id { get; set; }
	public int SafetyAlertId { get; set; }
	public SafetyAlert SafetyAlert { get; set; } = null!;

	public string OfficerName { get; set; } = string.Empty;
	public string ActionTaken { get; set; } = string.Empty;
	public string Remarks { get; set; } = string.Empty;
	public DateTime ResolvedAt { get; set; } = DateTime.Now;
}