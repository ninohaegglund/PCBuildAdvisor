using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PCBuildAdvisor.Api.Configuration;
using PCBuildAdvisor.Api.Controllers;
using PCBuildAdvisor.Api.DTOs;
using PCBuildAdvisor.Api.Models.Builds;
using PCBuildAdvisor.Api.Services;
using PCBuildAdvisor.Api.Services.Interfaces;
using Xunit;

namespace PCBuildAdvisor.Api.Tests;

public sealed class BuildTipsTests
{
    [Fact]
    public async Task MissingApiKeyReturnsNonEmptyRuleBasedTips()
    {
        var generator = new FakeGenerator();
        var service = CreateService(generator, apiKey: null);

        var response = await service.GetTipsAsync(new BuildTipsRequest { Build = new ComputerBuild() });

        Assert.False(response.IsAiGenerated);
        Assert.NotEmpty(response.Tips);
        Assert.Equal(0, generator.Calls);
    }

    [Fact]
    public async Task ProviderExceptionFallsBackToRuleBasedTips()
    {
        var generator = new FakeGenerator { Exception = new InvalidOperationException("429 rate limited") };
        var service = CreateService(generator, "test-key");

        var response = await service.GetTipsAsync(new BuildTipsRequest { Build = new ComputerBuild() });

        Assert.False(response.IsAiGenerated);
        Assert.NotEmpty(response.Tips);
    }

    [Fact]
    public async Task IdenticalRequestsUseCachedProviderResult()
    {
        var generator = new FakeGenerator { Response = "{\"tips\":[{\"category\":\"fit\",\"title\":\"Check fit\",\"advice\":\"Verify clearance.\"},{\"category\":\"power\",\"title\":\"Check power\",\"advice\":\"Verify connectors.\"},{\"category\":\"memory\",\"title\":\"Check RAM\",\"advice\":\"Verify module count.\"}]}" };
        var service = CreateService(generator, "test-key");
        var request = new BuildTipsRequest { Build = new ComputerBuild { Name = "same" } };

        var first = await service.GetTipsAsync(request);
        var second = await service.GetTipsAsync(request);

        Assert.True(first.IsAiGenerated);
        Assert.True(second.IsAiGenerated);
        Assert.Equal(1, generator.Calls);
    }

    [Fact]
    public async Task TipsEndpointRejectsNullBuild()
    {
        var controller = new BuildController(null!, null!, new StubTips());

        var response = await controller.GetTips(new BuildTipsRequest { Build = null }, default);

        Assert.IsType<BadRequestObjectResult>(response.Result);
    }

    private static GeminiBuildTipService CreateService(FakeGenerator generator, string? apiKey) => new(
        new MemoryCache(new MemoryCacheOptions()),
        Options.Create(new GeminiOptions { ApiKey = apiKey }),
        generator,
        NullLogger<GeminiBuildTipService>.Instance);

    private sealed class FakeGenerator : IGeminiContentGenerator
    {
        public int Calls { get; private set; }
        public string? Response { get; init; }
        public Exception? Exception { get; init; }

        public Task<string?> GenerateAsync(string apiKey, string model, string prompt, CancellationToken cancellationToken)
        {
            Calls++;
            if (Exception is not null) throw Exception;
            return Task.FromResult(Response);
        }
    }

    private sealed class StubTips : IBuildTipService
    {
        public Task<BuildTipsResponse> GetTipsAsync(BuildTipsRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new BuildTipsResponse());
    }
}
