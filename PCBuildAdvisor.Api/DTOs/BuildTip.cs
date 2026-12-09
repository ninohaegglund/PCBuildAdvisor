namespace PCBuildAdvisor.Api.DTOs;

public sealed class BuildTip
{
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Advice { get; set; } = string.Empty;
}
