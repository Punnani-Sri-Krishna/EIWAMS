using EIWAMS.API.Helpers;
using EIWAMS.Application.Constants;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Domain.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace EIWAMS.API.Functions;

/// <summary>Employee photo used by card reviewers on the card-request detail page.</summary>
public sealed class EmployeeFunctions(IServiceProvider services, IEmployeeService service) : FunctionBase(services)
{
    [Function(nameof(Employees_GetPhoto))]
    public async Task<IActionResult> Employees_GetPhoto([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/employees/{id:int}/photo")] HttpRequest req, int id)
        => Ok(await service.GetPhotoAsync(id));
}

/// <summary>ID card requests: submission, search, stage queues and stage decisions.</summary>
public sealed class CardFunctions(IServiceProvider services, ICardService service) : FunctionBase(services)
{
    [Function(nameof(SearchCardRequests))]
    public async Task<IActionResult> SearchCardRequests([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/card-requests")] HttpRequest req)
        => Ok(await service.SearchRequestsAsync(BindQuery<CardRequestQuery>(req)));

    [Function(nameof(CardRequests_Queue))]
    public async Task<IActionResult> CardRequests_Queue([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/card-requests/queue")] HttpRequest req)
        => Ok(await service.QueueRequestsAsync(BindQuery<CardRequestQueueQuery>(req)));

    [Function(nameof(CardRequests_Get))]
    public async Task<IActionResult> CardRequests_Get([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "v1/card-requests/{id:long}")] HttpRequest req, long id)
        => Ok(await service.GetRequestAsync(id));

    [Function(nameof(CreateCardRequest))]
    public async Task<IActionResult> CreateCardRequest([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "v1/card-requests")] HttpRequest req)
        => Created(await service.CreateRequestAsync(await ReadBodyAsync<CreateCardRequestRequest>(req)));

    [Function(nameof(CardRequests_Decide))]
    public async Task<IActionResult> CardRequests_Decide([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "v1/card-requests/{id:long}/decision")] HttpRequest req, long id)
        => Ok(await service.DecideRequestAsync(id, await ReadBodyAsync<CardRequestDecisionRequest>(req)), ApiMessages.Updated);
}
