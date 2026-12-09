using Google.GenAI;
using Google.GenAI.Types;
using PCBuildAdvisor.Api.Services.Interfaces;

namespace PCBuildAdvisor.Api.Services;

public sealed class GeminiContentGenerator : IGeminiContentGenerator
{
    public async Task<string?> GenerateAsync(string apiKey, string model, string prompt, CancellationToken cancellationToken)
    {
        var client = new Client(apiKey: apiKey);
        var response = await client.Models.GenerateContentAsync(model, prompt, new GenerateContentConfig
        {
            SystemInstruction = new Content
            {
                Parts = [new Part { Text = "Return strictly valid JSON only, matching {\"tips\":[{\"category\":string,\"title\":string,\"advice\":string}]}. Return 3 to 5 concise, actionable tips. Stay grounded ONLY in submitted components, prices, warnings, and unverified checks. Never invent prices, benchmark FPS numbers, or component facts. Cover warnings, tier compromises and unverified checks; purpose/resolution suitability and potential bottlenecks; and practical physical checks not covered by the evaluator such as BIOS support, M.2/SATA slots, RAM module count, PSU connectors, and cooler clearance. Mark unknown facts as checks the user should verify." }]
            },
            ResponseMimeType = "application/json",
            Temperature = 0.2,
            MaxOutputTokens = 900
        }, cancellationToken);

        return response.Candidates?.SelectMany(candidate => candidate.Content?.Parts ?? [])
            .Select(part => part.Text).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
    }
}
