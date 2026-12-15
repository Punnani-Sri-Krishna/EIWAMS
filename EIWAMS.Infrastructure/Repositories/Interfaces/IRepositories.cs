using EIWAMS.Application.Common;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Application.Models.DTOs.Insights;
using EIWAMS.Infrastructure.Auth;

namespace EIWAMS.Infrastructure.Repositories.Interfaces;

public interface IIdentityRepository
{
    Task<CurrentUserDto?> GetUserContextAsync(int userId);

    Task<EntraUserDto?> ResolveEntraUserAsync(TokenIdentity identity);

    Task<IReadOnlyList<DevUserDto>> GetDevUsersAsync();

    Task<LookupsDto> GetLookupsAsync(ActorContext actor);

    Task<MyProfileDto> GetMyProfileAsync(ActorContext actor);

    Task<MyProfileDto> UpdateMyProfileAsync(ActorContext actor, UpdateMyProfileRequest request);

    Task<PhotoDto> GetMyPhotoAsync(ActorContext actor);

    Task<PhotoInfoDto> PutMyPhotoAsync(ActorContext actor, PhotoUploadRequest request);
}

public interface IEmployeeRepository
{
    Task<PhotoDto> GetPhotoAsync(ActorContext actor, int employeeId);
}

public interface ICardRepository
{
    Task<PagedResult<CardRequestDto>> SearchRequestsAsync(ActorContext actor, CardRequestQuery query);

    Task<PagedResult<CardRequestDto>> QueueRequestsAsync(ActorContext actor, CardRequestQueueQuery query);

    Task<CardRequestDetailDto> GetRequestAsync(ActorContext actor, long cardRequestId);

    Task<CardRequestDetailDto> CreateRequestAsync(ActorContext actor, CreateCardRequestRequest request);

    Task<CardRequestDetailDto> DecideRequestAsync(ActorContext actor, long cardRequestId, CardRequestDecisionRequest request);
}

public interface IInsightsRepository
{
    Task<HomeDashboardDto> GetHomeAsync(ActorContext actor);
}
