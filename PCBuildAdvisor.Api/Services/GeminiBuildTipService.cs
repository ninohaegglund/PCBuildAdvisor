using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PCBuildAdvisor.Api.Configuration;
using PCBuildAdvisor.Api.DTOs;
using PCBuildAdvisor.Api.Models.Builds;
using PCBuildAdvisor.Api.Services.Interfaces;

namespace PCBuildAdvisor.Api.Services;

public sealed class GeminiBuildTipService(
    IMemoryCache cache,
    IOptions<GeminiOptions> options,
    IGeminiContentGenerator generator,
    ILogger<GeminiBuildTipService> logger) : IBuildTipService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<BuildTipsResponse> GetTipsAsync(BuildTipsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Build);

        var evaluated = request.Warnings is null || request.UnverifiedChecks is null
            ? BuildCompatibilityEvaluator.Evaluate(request.Build)
            : null;
        var warnings = request.Warnings ?? evaluated!.Warnings;
        var unverified = request.UnverifiedChecks ?? evaluated!.UnverifiedChecks;
        var model = string.IsNullOrWhiteSpace(options.Value.Model) ? "gemini-3.5-flash-lite" : options.Value.Model;
        var keyData = JsonSerializer.Serialize(new
        {
            request.Build, request.Purpose, request.TargetResolution, warnings, unverified, model
        }, JsonOptions);
        var cacheKey = "build-tips:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyData)));
        if (cache.TryGetValue(cacheKey, out BuildTipsResponse? cached) && cached is not null)
            return Clone(cached);

        var fallback = CreateFallback(request.Build, warnings, unverified);
        var apiKey = options.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.LogWarning("Gemini API key is not configured; returning rule-based build tips.");
            return fallback;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var prompt = JsonSerializer.Serialize(new
            {
                build = request.Build,
                purpose = request.Purpose ?? request.Build.Purpose?.ToString(),
                targetResolution = request.TargetResolution ?? request.Build.TargetResolution?.ToString(),
                warnings,
                unverifiedChecks = unverified
            }, JsonOptions);
            var json = await generator.GenerateAsync(apiKey, model, prompt, timeout.Token);
            var parsed = ParseTips(json);
            if (parsed is null)
                throw new InvalidOperationException("Gemini returned an invalid tips payload.");
            var response = new BuildTipsResponse { Tips = parsed, IsAiGenerated = true };
            cache.Set(cacheKey, Clone(response), TimeSpan.FromMinutes(30));
            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Gemini build tips are unavailable; returning rule-based tips.");
            return fallback;
        }
    }

    private static List<BuildTip>? ParseTips(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var parsed = JsonSerializer.Deserialize<BuildTipsResponse>(json, JsonOptions)?.Tips;
            if (parsed is null || parsed.Count is < 3 or > 5 || parsed.Any(tip =>
                    string.IsNullOrWhiteSpace(tip.Category) || string.IsNullOrWhiteSpace(tip.Title) || string.IsNullOrWhiteSpace(tip.Advice)))
                return null;
            return parsed;
        }
        catch (JsonException) { return null; }
    }

    private static BuildTipsResponse CreateFallback(ComputerBuild build, IReadOnlyList<string> warnings, IReadOnlyList<string> unverified)
    {
        var tips = new List<BuildTip>();
        foreach (var warning in warnings.Take(2))
            tips.Add(new BuildTip { Category = "compatibility", Title = "Review a build warning", Advice = warning });
        foreach (var check in unverified.Take(Math.Max(0, 3 - tips.Count)))
            tips.Add(new BuildTip { Category = "verification", Title = "Verify an unchecked detail", Advice = check });

        if (build.Motherboard is null)
            tips.Add(new BuildTip { Category = "missing-component", Title = "Choose a motherboard", Advice = "Add a motherboard, then verify its CPU socket, memory generation, case fit, and available M.2/SATA slots." });
        if (build.Storage.Count == 0)
            tips.Add(new BuildTip { Category = "missing-component", Title = "Add storage", Advice = "Choose storage and confirm the motherboard has the required M.2 or SATA connections." });
        if (build.Memory.Count == 0)
            tips.Add(new BuildTip { Category = "missing-component", Title = "Add memory", Advice = "Select memory and check the motherboard's supported generation, module count, and slot capacity." });
        if (build.PowerSupply is null)
            tips.Add(new BuildTip { Category = "missing-component", Title = "Choose a power supply", Advice = "Confirm the PSU has enough wattage headroom and the connectors needed by the selected CPU and GPU." });
        if (build.Case is null)
            tips.Add(new BuildTip { Category = "missing-component", Title = "Choose a case", Advice = "Check motherboard fit, GPU length, and CPU cooler height against the case clearances." });
        if (tips.Count < 3)
            tips.Add(new BuildTip { Category = "physical-check", Title = "Check physical compatibility", Advice = "Before buying, verify BIOS support, motherboard storage slots, RAM module count, PSU connectors, and cooler clearance against manufacturer specifications." });
        return new BuildTipsResponse { Tips = tips.Take(5).ToList(), IsAiGenerated = false };
    }

    private static BuildTipsResponse Clone(BuildTipsResponse response) => new()
    {
        IsAiGenerated = response.IsAiGenerated,
        Tips = response.Tips.Select(tip => new BuildTip { Category = tip.Category, Title = tip.Title, Advice = tip.Advice }).ToList()
    };
}
