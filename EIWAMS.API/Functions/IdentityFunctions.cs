using EIWAMS.API.Helpers;
using EIWAMS.Application.Common;
using EIWAMS.Application.Constants;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Domain.Services.Interfaces;
using EIWAMS.Infrastructure.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace EIWAMS.API.Functions;

/// <summary>Authentication configuration, current user, self-service profile and photo, and lookups.</summary>
public sealed class IdentityFunctions(IServiceProvider services, IIdentityService service, AuthOptions authOptions) : FunctionBase(services)
{
    [Function(nameof(GetAuthConfig))]
    public IActionResult GetAuthConfig([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "auth/config")] HttpRequest req)
        => Ok(authOptions.ToPublicConfig());

    [Function(nameof(GetDevUsers))]
    public async Task<IActionResult> GetDevUsers([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/dev/users")] HttpRequest req)
    {
        if (authOptions.Mode != AuthMode.DevHeader)
        {
            throw AppException.NotFound(ApiMessages.NotFound);
        }

        return Ok(await service.GetDevUsersAsync());
    }

    [Function(nameof(GetMe))]
    public IActionResult GetMe([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/me")] HttpRequest req)
        => Ok(service.GetMe());

    [Function(nameof(Me_GetProfile))]
    public async Task<IActionResult> Me_GetProfile([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/me/profile")] HttpRequest req)
        => Ok(await service.GetMyProfileAsync());

    [Function(nameof(Me_UpdateProfile))]
    public async Task<IActionResult> Me_UpdateProfile([HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "v1/me/profile")] HttpRequest req)
        => Ok(await service.UpdateMyProfileAsync(await ReadBodyAsync<UpdateMyProfileRequest>(req)), ApiMessages.Updated);

    [Function(nameof(Me_GetPhoto))]
    public async Task<IActionResult> Me_GetPhoto([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/me/photo")] HttpRequest req)
        => Ok(await service.GetMyPhotoAsync());

    [Function(nameof(Me_PutPhoto))]
    public async Task<IActionResult> Me_PutPhoto([HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "v1/me/photo")] HttpRequest req)
        => Ok(await service.PutMyPhotoAsync(await ReadBodyAsync<PhotoUploadRequest>(req)), ApiMessages.Updated);

    [Function(nameof(GetLookups))]
    public async Task<IActionResult> GetLookups([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/lookups")] HttpRequest req)
        => Ok(await service.GetLookupsAsync());
}
