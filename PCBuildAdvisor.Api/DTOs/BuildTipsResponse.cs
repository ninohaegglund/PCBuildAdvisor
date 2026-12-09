namespace PCBuildAdvisor.Api.DTOs;

public sealed class BuildTipsResponse
{
    public List<BuildTip> Tips { get; set; } = [];
    public bool IsAiGenerated { get; set; }
}
