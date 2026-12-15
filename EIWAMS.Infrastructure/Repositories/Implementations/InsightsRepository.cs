using System.Text.Json;
using EIWAMS.Application.Common;
using EIWAMS.Application.Constants;
using EIWAMS.Application.Models.DTOs.Insights;
using EIWAMS.Infrastructure.DataAccessLayer;
using EIWAMS.Infrastructure.Repositories.Interfaces;

namespace EIWAMS.Infrastructure.Repositories.Implementations;

public sealed class InsightsRepository(IDbConnectionFactory factory) : RepositoryBase(factory), IInsightsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>The procedure returns the whole home payload as one JSON document; sections not modelled here are ignored.</summary>
    public async Task<HomeDashboardDto> GetHomeAsync(ActorContext actor)
    {
        string json = await QuerySingleAsync<string>(StoredProcedures.DashboardHome, Read(actor));
        return JsonSerializer.Deserialize<HomeDashboardDto>(json, JsonOptions)
            ?? throw new InvalidOperationException("Dashboard home procedure returned an empty payload.");
    }
}
