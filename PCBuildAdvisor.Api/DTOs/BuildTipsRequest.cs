using PCBuildAdvisor.Api.Models.Builds;

namespace PCBuildAdvisor.Api.DTOs;

public sealed class BuildTipsRequest
{
    public ComputerBuild? Build { get; set; }
    public string? Purpose { get; set; }
    public string? TargetResolution { get; set; }
    public List<string>? Warnings { get; set; }
    public List<string>? UnverifiedChecks { get; set; }
}
