using EIWAMS.API.Helpers;
using EIWAMS.API.Middleware;
using EIWAMS.Application.Abstractions;
using EIWAMS.Application.Common;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Common;
using EIWAMS.Domain.Services.Implementations;
using EIWAMS.Infrastructure.Repositories.Interfaces;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace EIWAMS.Tests.Unit;

public class ServiceAndHelperTests
{
    private static readonly ActorContext Actor = new(3, ["Manager"], ["Cards.ManagerApprove"], Guid.NewGuid(), "127.0.0.1");

    private static ICurrentUserAccessor Accessor()
    {
        var accessor = Substitute.For<ICurrentUserAccessor>();
        accessor.GetActor().Returns(Actor);
        return accessor;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task CardService_RejectWithoutCommentsNeverReachesDatabase(string? comments)
    {
        var repository = Substitute.For<ICardRepository>();
        var service = new CardService(repository, Accessor());

        AppException ex = await Assert.ThrowsAsync<AppException>(() =>
            service.DecideRequestAsync(11, new CardRequestDecisionRequest { Action = "Reject", Comments = comments, Version = [1] }));

        Assert.Equal(ErrorType.Validation, ex.ErrorType);
        await repository.DidNotReceiveWithAnyArgs().DecideRequestAsync(default!, default, default!);
    }

    [Fact]
    public async Task CardService_ApprovePassesActorFromRequestContext()
    {
        var repository = Substitute.For<ICardRepository>();
        repository.DecideRequestAsync(Actor, 11, Arg.Any<CardRequestDecisionRequest>()).Returns(new CardRequestDetailDto { Status = "PendingHR" });
        var service = new CardService(repository, Accessor());

        CardRequestDetailDto result = await service.DecideRequestAsync(11, new CardRequestDecisionRequest { Action = "Approve", Version = [1] });

        Assert.Equal("PendingHR", result.Status);
        await repository.Received(1).DecideRequestAsync(Actor, 11, Arg.Any<CardRequestDecisionRequest>());
    }

    [Fact]
    public async Task CardService_CreatePassesActorFromRequestContext()
    {
        var repository = Substitute.For<ICardRepository>();
        var request = new CreateCardRequestRequest { RequestType = "New" };
        var expected = new CardRequestDetailDto { Status = "PendingManager" };
        repository.CreateRequestAsync(Actor, request).Returns(expected);
        var service = new CardService(repository, Accessor());

        Assert.Same(expected, await service.CreateRequestAsync(request));
        await repository.Received(1).CreateRequestAsync(Actor, request);
    }

    [Fact]
    public void BindQuery_InvalidNumberIsValidationErrorAndSearchIsKeptAsData()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?page=abc");
        Assert.Throws<AppException>(() => FunctionBase.BindQuery<PagedQuery>(context.Request));

        context.Request.QueryString = QueryString.Create("search", "x' OR 1=1 --");
        Assert.Equal("x' OR 1=1 --", FunctionBase.BindQuery<PagedQuery>(context.Request).Search);
    }

    [Fact]
    public void BindQuery_BindsCardRequestFiltersCaseInsensitively()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?STATUS=PendingHR&page=2&pageSize=50");
        CardRequestQuery query = FunctionBase.BindQuery<CardRequestQuery>(context.Request);
        Assert.Equal("PendingHR", query.Status);
        Assert.Equal(2, query.Page);
        Assert.Equal(50, query.PageSize);
    }

    [Fact]
    public void RateLimiter_FixedWindowPerKey()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var limiter = new RateLimiter(clock);

        Assert.True(limiter.TryAcquire("u1:SomeFunction", 2));
        Assert.True(limiter.TryAcquire("u1:SomeFunction", 2));
        Assert.False(limiter.TryAcquire("u1:SomeFunction", 2));
        Assert.True(limiter.TryAcquire("u2:SomeFunction", 2));

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(limiter.TryAcquire("u1:SomeFunction", 2));
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public void Advance(TimeSpan by) => _now += by;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}