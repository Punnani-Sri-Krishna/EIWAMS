using EIWAMS.API.Helpers;
using EIWAMS.Domain.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace EIWAMS.API.Functions;

/// <summary>Role-driven home dashboard.</summary>
public sealed class InsightsFunctions(IServiceProvider services, IInsightsService service) : FunctionBase(services)
{
    [Function(nameof(Dashboard_Home))]
    public async Task<IActionResult> Dashboard_Home([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/dashboard/home")] HttpRequest req)
        => Ok(await service.GetHomeAsync());
}
