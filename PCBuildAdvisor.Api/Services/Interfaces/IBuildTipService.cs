using PCBuildAdvisor.Api.DTOs;

namespace PCBuildAdvisor.Api.Services.Interfaces;

public interface IBuildTipService
{
    Task<BuildTipsResponse> GetTipsAsync(BuildTipsRequest request, CancellationToken cancellationToken = default);
}
