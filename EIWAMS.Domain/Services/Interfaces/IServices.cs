using EIWAMS.Application.Common;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Application.Models.DTOs.Insights;

namespace EIWAMS.Domain.Services.Interfaces;

public interface IIdentityService
{
    CurrentUserDto GetMe();

    Task<IReadOnlyList<DevUserDto>> GetDevUsersAsync();

    Task<LookupsDto> GetLookupsAsync();

    Task<MyProfileDto> GetMyProfileAsync();

    Task<MyProfileDto> UpdateMyProfileAsync(UpdateMyProfileRequest request);

    Task<PhotoDto> GetMyPhotoAsync();

    Task<PhotoInfoDto> PutMyPhotoAsync(PhotoUploadRequest request);
}

public interface IEmployeeService
{
    Task<PhotoDto> GetPhotoAsync(int employeeId);
}

public interface ICardService
{
    Task<PagedResult<CardRequestDto>> SearchRequestsAsync(CardRequestQuery query);

    Task<PagedResult<CardRequestDto>> QueueRequestsAsync(CardRequestQueueQuery query);

    Task<CardRequestDetailDto> GetRequestAsync(long cardRequestId);

    Task<CardRequestDetailDto> CreateRequestAsync(CreateCardRequestRequest request);

    Task<CardRequestDetailDto> DecideRequestAsync(long cardRequestId, CardRequestDecisionRequest request);
}

public interface IInsightsService
{
    Task<HomeDashboardDto> GetHomeAsync();
}
