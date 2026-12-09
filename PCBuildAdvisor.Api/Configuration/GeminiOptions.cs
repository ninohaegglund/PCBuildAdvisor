namespace PCBuildAdvisor.Api.Configuration;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gemini-3.5-flash-lite";
}
