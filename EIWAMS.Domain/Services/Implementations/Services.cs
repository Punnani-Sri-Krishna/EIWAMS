using EIWAMS.Application.Abstractions;
using EIWAMS.Application.Common;
using EIWAMS.Application.Constants;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Application.Models.DTOs.Insights;
using EIWAMS.Domain.Services.Interfaces;
using EIWAMS.Infrastructure.Repositories.Interfaces;

namespace EIWAMS.Domain.Services.Implementations;

public sealed class IdentityService(IIdentityRepository repository, ICurrentUserAccessor currentUser) : IIdentityService
{
    public CurrentUserDto GetMe() => currentUser.User ?? throw AppException.Unauthorized(ApiMessages.Unauthenticated);

    public Task<IReadOnlyList<DevUserDto>> GetDevUsersAsync() => repository.GetDevUsersAsync();

    public Task<LookupsDto> GetLookupsAsync() => repository.GetLookupsAsync(currentUser.GetActor());

    public Task<MyProfileDto> GetMyProfileAsync() => repository.GetMyProfileAsync(currentUser.GetActor());

    public Task<MyProfileDto> UpdateMyProfileAsync(UpdateMyProfileRequest request)
        => repository.UpdateMyProfileAsync(currentUser.GetActor(), request);

    public Task<PhotoDto> GetMyPhotoAsync() => repository.GetMyPhotoAsync(currentUser.GetActor());

    public Task<PhotoInfoDto> PutMyPhotoAsync(PhotoUploadRequest request)
    {
        ValidatePhoto(request);
        return repository.PutMyPhotoAsync(currentUser.GetActor(), request);
    }

    private static void ValidatePhoto(PhotoUploadRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PhotoBase64) || string.IsNullOrWhiteSpace(request.PhotoContentType))
            throw AppException.Validation(ApiMessages.ValidationFailed, ["photoContentType and photoBase64 are required."]);
        string value = request.PhotoBase64.Trim();
        int comma = value.IndexOf(',');
        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            value = value[(comma + 1)..];
        byte[] bytes;
        try { bytes = Convert.FromBase64String(value); }
        catch (FormatException) { throw AppException.Validation(ApiMessages.ValidationFailed, ["photoBase64 must be valid base64."]); }
        bool signatureMatches = request.PhotoContentType switch
        {
            "image/jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "image/png" => bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            _ => false
        };
        if (bytes.Length is < 1 or > 1_048_576 || !signatureMatches)
            throw AppException.Validation(ApiMessages.ValidationFailed, ["Photo must be JPEG or PNG and no larger than 1 MB."]);
    }
}

public sealed class EmployeeService(IEmployeeRepository repository, ICurrentUserAccessor currentUser) : IEmployeeService
{
    public Task<PhotoDto> GetPhotoAsync(int employeeId) => repository.GetPhotoAsync(currentUser.GetActor(), employeeId);
}

public sealed class CardService(ICardRepository repository, ICurrentUserAccessor currentUser) : ICardService
{
    public Task<PagedResult<CardRequestDto>> SearchRequestsAsync(CardRequestQuery query) => repository.SearchRequestsAsync(currentUser.GetActor(), query);

    public Task<PagedResult<CardRequestDto>> QueueRequestsAsync(CardRequestQueueQuery query)
        => repository.QueueRequestsAsync(currentUser.GetActor(), query);

    public Task<CardRequestDetailDto> GetRequestAsync(long cardRequestId)
        => repository.GetRequestAsync(currentUser.GetActor(), cardRequestId);

    public Task<CardRequestDetailDto> CreateRequestAsync(CreateCardRequestRequest request)
        => repository.CreateRequestAsync(currentUser.GetActor(), request);

    public Task<CardRequestDetailDto> DecideRequestAsync(long cardRequestId, CardRequestDecisionRequest request)
    {
        if (request.Action == "Reject" && string.IsNullOrWhiteSpace(request.Comments))
        {
            throw AppException.Validation(ApiMessages.ValidationFailed, ["Comments are required when rejecting a card request."]);
        }

        return repository.DecideRequestAsync(currentUser.GetActor(), cardRequestId, request);
    }
}

public sealed class InsightsService(IInsightsRepository repository, ICurrentUserAccessor currentUser) : IInsightsService
{
    public Task<HomeDashboardDto> GetHomeAsync() => repository.GetHomeAsync(currentUser.GetActor());
}
