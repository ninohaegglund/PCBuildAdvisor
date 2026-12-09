namespace PCBuildAdvisor.Api.Services.Interfaces;

public interface IGeminiContentGenerator
{
    Task<string?> GenerateAsync(string apiKey, string model, string prompt, CancellationToken cancellationToken);
}
