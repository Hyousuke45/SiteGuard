namespace SiteGuard.Domain.Entities;

public class AppSetting
{
    public int Id { get; set; } = 1;
    public string VideoStorageDirectory { get; set; } = string.Empty;
    public string ActiveOfficerName { get; set; } = "Safety Officer Reyes";
    public double MinConfidenceThreshold { get; set; } = 0.75;
}