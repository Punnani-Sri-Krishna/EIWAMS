using System.Data;
using System.Text.Json;
using Dapper;
using EIWAMS.Application.Common;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Application.Models.DTOs.Insights;
using EIWAMS.Infrastructure.Auth;
using EIWAMS.Infrastructure.DataAccessLayer;
using EIWAMS.Infrastructure.Repositories.Implementations;
using Microsoft.Data.SqlClient;

namespace EIWAMS.Tests.Integration;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseCollection
{
    public const string Name = "Database";
}

/// <summary>SDD 17.2 core cases for the mid-semester scope, executed against the stored procedures in a disposable *_Test database.</summary>
[Collection(DatabaseCollection.Name)]
public class BusinessRuleTests
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0];
    private static readonly Lazy<Task<TestFixture>> SharedFixture = new(CreateFixtureAsync);
    private readonly IDbConnectionFactory _factory = new SqlDbConnectionFactory(TestDatabase.ConnectionString);

    private static ActorContext Actor(int userId) => new(userId, [], [], Guid.NewGuid(), "127.0.0.1");

    private async Task<TestFixture> EnsureFixtureAsync()
    {
        string? skipReason = await TestDatabase.EnsureDeployedAsync();
        Skip.If(skipReason is not null, skipReason);
        return await SharedFixture.Value;
    }

    private static string Unique(string prefix) => prefix + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private static async Task<T> ScalarAsync<T>(string sql, object? args = null)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        return await connection.ExecuteScalarAsync<T>(sql, args) ?? throw new InvalidOperationException(sql);
    }

    private static async Task<T> ProcAsync<T>(string procedure, object parameters)
    {
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        return await connection.QueryFirstAsync<T>(procedure, parameters, commandType: CommandType.StoredProcedure);
    }

    private static async Task<TestFixture> CreateFixtureAsync()
    {
        int adminUserId = await ScalarAsync<int>("""
            SELECT TOP (1) u.UserId
            FROM dbo.Users u
            JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
            JOIN dbo.Roles r ON r.RoleId = ur.RoleId
            WHERE r.RoleName = N'SystemAdmin' AND u.IsActive = 1
            ORDER BY u.UserId;
            """);
        if (adminUserId <= 0)
        {
            throw new InvalidOperationException("The test database has no active SystemAdmin bootstrap user.");
        }

        DepartmentRow department = await ProcAsync<DepartmentRow>("dbo.usp_Department_Save", new
        {
            ActorUserId = adminUserId,
            DepartmentId = (int?)null,
            DepartmentCode = Unique("TST"),
            DepartmentName = "Integration Test Department",
            HeadUserId = (int?)null,
            IsActive = true,
            CorrelationId = Guid.NewGuid(),
            IpAddress = "127.0.0.1",
        });
        LocationRow campus = await SaveLocationAsync(adminUserId, null, "TSTC", "Integration Test Campus", "Campus");
        LocationRow building = await SaveLocationAsync(adminUserId, campus.LocationId, "TSTB", "Integration Test Building", "Building");
        LocationRow floor = await SaveLocationAsync(adminUserId, building.LocationId, "TSTF", "Integration Test Floor", "Floor");

        var fixture = new TestFixture(adminUserId, department, building, floor);
        fixture.Manager = await CreateActorAsync(fixture, "Manager", "Fixture Manager", null);
        fixture.Hr = await CreateActorAsync(fixture, "HRAdmin", "Fixture HR", null);
        fixture.Security = await CreateActorAsync(fixture, "SecurityTeam", "Fixture Security", null);
        fixture.IdCard = await CreateActorAsync(fixture, "IdCardTeam", "Fixture IdCard", null);
        return fixture;
    }

    private static Task<LocationRow> SaveLocationAsync(int adminUserId, int? parentId, string codePrefix, string name, string type)
        => ProcAsync<LocationRow>("dbo.usp_Location_Save", new
        {
            ActorUserId = adminUserId,
            LocationId = (int?)null,
            ParentLocationId = parentId,
            LocationCode = Unique(codePrefix),
            LocationName = name,
            LocationType = type,
            IsRestricted = false,
            IsActive = true,
            TimeZone = "UTC",
            CorrelationId = Guid.NewGuid(),
            IpAddress = "127.0.0.1",
        });

    private static async Task<TestActor> CreateActorAsync(TestFixture fixture, string roleName, string displayName, int? managerEmployeeId)
    {
        string employeeNumber = Unique("TSTEMP");
        EmployeeRow employee = await ProcAsync<EmployeeRow>("dbo.usp_Employee_Create", new
        {
            ActorUserId = fixture.AdminUserId,
            EmployeeNumber = employeeNumber,
            FirstName = displayName.Split(' ')[0],
            LastName = displayName.Split(' ').Last(),
            WorkEmail = $"{employeeNumber.ToLowerInvariant()}@example.test",
            EmployeeType = "Permanent",
            DepartmentId = fixture.Department.DepartmentId,
            ManagerEmployeeId = managerEmployeeId,
            LocationId = fixture.Floor.LocationId,
            JoinDate = DateTime.UtcNow.Date,
            EndDate = (DateTime?)null,
            UserId = (int?)null,
            Designation = displayName,
            CorrelationId = Guid.NewGuid(),
            IpAddress = "127.0.0.1",
        });

        var identity = await new IdentityRepository(new SqlDbConnectionFactory(TestDatabase.ConnectionString))
            .ResolveEntraUserAsync(new TokenIdentity(Guid.NewGuid(), Guid.NewGuid(), employee.WorkEmail, displayName));
        if (identity is null || identity.UserId <= 0)
        {
            throw new InvalidOperationException($"Could not provision test identity for employee {employee.EmployeeNumber}.");
        }

        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        var roleIds = (await connection.QueryAsync<int>(
            "SELECT RoleId FROM dbo.Roles WHERE RoleName IN @Names",
            new { Names = new[] { "Employee", roleName } })).ToArray();
        if (roleIds.Length != (roleName == "Employee" ? 1 : 2))
        {
            throw new InvalidOperationException($"Required test role '{roleName}' was not seeded.");
        }

        await connection.ExecuteAsync("dbo.usp_AdminEmployee_Save", new
        {
            ActorUserId = fixture.AdminUserId,
            EmployeeId = employee.EmployeeId,
            RoleIds = JsonSerializer.Serialize(roleIds),
            ManagerEmployeeId = managerEmployeeId,
            DepartmentId = fixture.Department.DepartmentId,
            LocationId = fixture.Floor.LocationId,
            Designation = displayName,
            IsActive = true,
            AllFacilities = true,
            FacilityIds = "[]",
            CorrelationId = Guid.NewGuid(),
            IpAddress = "127.0.0.1",
        }, commandType: CommandType.StoredProcedure);

        return new TestActor(identity.UserId, employee.EmployeeId);
    }

    private static Task<TestActor> CreateRequesterAsync(TestFixture fixture)
        => CreateActorAsync(fixture, "Employee", "Fixture Requester", fixture.Manager.EmployeeId);

    private static CreateCardRequestRequest CardRequest(string type, string? reason = null, bool withPhoto = false) => new()
    {
        RequestType = type,
        Reason = reason,
        MobileNumber = "+91 98450 12345",
        Address = "Integration Test Address",
        BloodGroup = "O+",
        EmergencyContactName = "Test Contact",
        EmergencyContactNumber = "+91 98450 54321",
        PhotoContentType = withPhoto ? "image/jpeg" : null,
        PhotoBase64 = withPhoto ? Convert.ToBase64String(JpegBytes) : null,
    };

    private static CardRequestDecisionRequest Decision(string action, byte[]? version, string? comments = null)
        => new() { Action = action, Comments = comments, Version = version };

    private static async Task<ErrorType> ErrorOf(Func<Task> action) => (await Assert.ThrowsAsync<AppException>(action)).ErrorType;

    private sealed record TestActor(int UserId, int EmployeeId);

    private sealed class DepartmentRow
    {
        public int DepartmentId { get; set; }
    }

    private sealed class LocationRow
    {
        public int LocationId { get; set; }
    }

    private sealed class EmployeeRow
    {
        public int EmployeeId { get; set; }

        public string EmployeeNumber { get; set; } = string.Empty;

        public string WorkEmail { get; set; } = string.Empty;
    }

    private sealed class TestFixture(int adminUserId, DepartmentRow department, LocationRow building, LocationRow floor)
    {
        public int AdminUserId { get; } = adminUserId;
        public DepartmentRow Department { get; } = department;
        public LocationRow Building { get; } = building;
        public LocationRow Floor { get; } = floor;
        public TestActor Manager { get; set; } = null!;
        public TestActor Hr { get; set; } = null!;
        public TestActor Security { get; set; } = null!;
        public TestActor IdCard { get; set; } = null!;
    }

    [SkippableFact]
    public async Task NewCardRequestFlowsManagerHrIdCardTeamToClosedWithHistory()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        var cards = new CardRepository(_factory);

        Assert.Equal(ErrorType.BusinessRule, await ErrorOf(() => cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New"))));

        CardRequestDetailDto request = await cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New", withPhoto: true));
        Assert.Equal("PendingManager", request.Status);
        Assert.True(request.HasPhoto);
        long id = request.CardRequestId;

        Assert.Equal(ErrorType.Conflict, await ErrorOf(() => cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New"))));
        Assert.Equal(ErrorType.Forbidden, await ErrorOf(() => cards.DecideRequestAsync(Actor(fixture.Hr.UserId), id, Decision("Approve", request.Version))));

        CardRequestDetailDto step = await cards.DecideRequestAsync(Actor(fixture.Manager.UserId), id, Decision("Approve", request.Version));
        Assert.Equal("PendingHR", step.Status);
        Assert.Equal(ErrorType.Conflict, await ErrorOf(() => cards.DecideRequestAsync(Actor(fixture.Manager.UserId), id, Decision("Approve", request.Version))));

        PagedResult<CardRequestDto> hrQueue = await cards.QueueRequestsAsync(Actor(fixture.Hr.UserId), new CardRequestQueueQuery { Stage = "HR", PageSize = 100 });
        Assert.Contains(hrQueue.Items, item => item.CardRequestId == id);

        step = await cards.DecideRequestAsync(Actor(fixture.Hr.UserId), id, Decision("Verify", step.Version));
        Assert.Equal("PendingIdCardTeam", step.Status);
        step = await cards.DecideRequestAsync(Actor(fixture.IdCard.UserId), id, Decision("Approve", step.Version));
        Assert.Equal("Printing", step.Status);
        step = await cards.DecideRequestAsync(Actor(fixture.IdCard.UserId), id, Decision("MarkPrinted", step.Version));
        Assert.Equal("ReadyToIssue", step.Status);
        Assert.NotNull(step.NewCardId);
        step = await cards.DecideRequestAsync(Actor(fixture.IdCard.UserId), id, Decision("Issue", step.Version));
        Assert.Equal("Closed", step.Status);

        CardRequestDetailDto detail = await cards.GetRequestAsync(Actor(requester.UserId), id);
        Assert.Equal(["Submit", "Approve", "Verify", "Approve", "MarkPrinted", "Issue"], detail.History.OrderBy(h => h.HistoryId).Select(h => h.Action).ToArray());
        Assert.Equal("Active", await ScalarAsync<string>("SELECT Status FROM dbo.RFIDCards WHERE CardId = @id", new { id = step.NewCardId }));
        Assert.Equal(ErrorType.Conflict, await ErrorOf(() => cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New"))));
    }

    [SkippableFact]
    public async Task LostCardRequestRequiresSecurityReviewAndRejectNeedsComments()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        var cards = new CardRepository(_factory);

        Assert.Equal(ErrorType.BusinessRule, await ErrorOf(() => cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("Lost", "Lost on the metro"))));

        await using (var connection = new SqlConnection(TestDatabase.ConnectionString))
        {
            await connection.ExecuteAsync("""
                INSERT dbo.RFIDCards (CardUid, EmployeeId, CardType, Status, IssuedAtUtc, ActivatedAtUtc, CreatedByUserId)
                VALUES (@Uid, @EmployeeId, N'Permanent', N'Active', SYSUTCDATETIME(), SYSUTCDATETIME(), @ActorUserId);
                """, new { Uid = Unique("04F"), requester.EmployeeId, ActorUserId = fixture.AdminUserId });
        }

        CardRequestDetailDto request = await cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("Lost", "Lost on the metro"));
        Assert.Equal("PendingManager", request.Status);
        Assert.Equal("Blocked", await ScalarAsync<string>("SELECT Status FROM dbo.RFIDCards WHERE CardId = @id", new { id = request.OldCardId }));

        Assert.Equal(ErrorType.Forbidden, await ErrorOf(() => cards.DecideRequestAsync(Actor(requester.UserId), request.CardRequestId, Decision("Approve", request.Version))));
        CardRequestDetailDto step = await cards.DecideRequestAsync(Actor(fixture.Manager.UserId), request.CardRequestId, Decision("Approve", request.Version));
        step = await cards.DecideRequestAsync(Actor(fixture.Hr.UserId), request.CardRequestId, Decision("Verify", step.Version));
        Assert.Equal("PendingSecurity", step.Status);

        Assert.Equal(ErrorType.Validation, await ErrorOf(() => cards.DecideRequestAsync(Actor(fixture.Security.UserId), request.CardRequestId, Decision("Reject", step.Version, " "))));
        CardRequestDetailDto rejected = await cards.DecideRequestAsync(Actor(fixture.Security.UserId), request.CardRequestId, Decision("Reject", step.Version, "Report the loss to the police first"));
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Report the loss to the police first", rejected.History.OrderBy(h => h.HistoryId).Last().Comments);
    }

    [SkippableFact]
    public async Task RequesterCanCancelOnlyBeforeHrVerification()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        var cards = new CardRepository(_factory);
        CardRequestDetailDto request = await cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New", withPhoto: true));

        Assert.Equal(ErrorType.Forbidden, await ErrorOf(() => cards.DecideRequestAsync(Actor(fixture.Manager.UserId), request.CardRequestId, Decision("Cancel", request.Version))));
        CardRequestDetailDto cancelled = await cards.DecideRequestAsync(Actor(requester.UserId), request.CardRequestId, Decision("Cancel", request.Version));
        Assert.Equal("Cancelled", cancelled.Status);
    }

    [SkippableFact]
    public async Task OtherEmployeesCannotSeeACardRequest()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        TestActor stranger = await CreateRequesterAsync(fixture);
        var cards = new CardRepository(_factory);
        CardRequestDetailDto request = await cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New", withPhoto: true));

        Assert.Equal(ErrorType.NotFound, await ErrorOf(() => cards.GetRequestAsync(Actor(stranger.UserId), request.CardRequestId)));
        PagedResult<CardRequestDto> mine = await cards.SearchRequestsAsync(Actor(stranger.UserId), new CardRequestQuery { Mine = true });
        Assert.DoesNotContain(mine.Items, item => item.CardRequestId == request.CardRequestId);
    }

    [SkippableFact]
    public async Task EmployeeProfileAndPhotoAreStoredAndReadableByCardReviewers()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        var repository = new IdentityRepository(_factory);
        ActorContext actor = Actor(requester.UserId);
        MyProfileDto profile = await repository.GetMyProfileAsync(actor);
        Assert.Equal(requester.EmployeeId, profile.EmployeeId);

        PhotoInfoDto info = await repository.PutMyPhotoAsync(actor, new PhotoUploadRequest
        {
            PhotoContentType = "image/jpeg",
            PhotoBase64 = Convert.ToBase64String(JpegBytes),
        });
        Assert.True(info.HasPhoto);
        PhotoDto photo = await repository.GetMyPhotoAsync(actor);
        Assert.Equal("image/jpeg", photo.ContentType);
        Assert.Equal(JpegBytes.Length, photo.SizeBytes);

        PhotoDto reviewed = await new EmployeeRepository(_factory).GetPhotoAsync(Actor(fixture.IdCard.UserId), requester.EmployeeId);
        Assert.Equal("image/jpeg", reviewed.ContentType);
        Assert.Equal(JpegBytes.Length, reviewed.SizeBytes);
    }

    [SkippableFact]
    public async Task LookupsReadExactlyTheResultSetsReturnedByTheLookupProcedure()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        LookupsDto lookups = await new IdentityRepository(_factory).GetLookupsAsync(Actor(fixture.AdminUserId));

        Assert.Contains(lookups.Departments, item => item.Id == fixture.Department.DepartmentId);
        Assert.Contains(lookups.Locations, item => item.Id == fixture.Building.LocationId);
        Assert.Contains(lookups.Employees, item => item.Id == fixture.Manager.EmployeeId);
        Assert.Contains("PendingIdCardTeam", lookups.CardRequestStatuses);
    }

    [SkippableFact]
    public async Task DashboardHomeReturnsRoleDrivenSectionsAndPersonalRequests()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        HomeDashboardDto result = await new InsightsRepository(_factory).GetHomeAsync(Actor(fixture.AdminUserId));
        Assert.NotNull(result.MyRequests);
        Assert.NotNull(result.PendingManager);
    }

    [SkippableTheory]
    [InlineData("UPDATE TOP (1) dbo.AuditLogs SET Summary = N'tampered'")]
    [InlineData("DELETE TOP (1) FROM dbo.AuditLogs")]
    public async Task AuditLogIsAppendOnly(string sql)
    {
        await EnsureFixtureAsync();
        await using var connection = new SqlConnection(TestDatabase.ConnectionString);
        SqlException ex = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(sql));
        Assert.Equal(50403, ex.Number);
    }

    [SkippableFact]
    public async Task SqlInjectionInSearchIsTreatedAsDataAndPageSizeIsCapped()
    {
        TestFixture fixture = await EnsureFixtureAsync();
        TestActor requester = await CreateRequesterAsync(fixture);
        var cards = new CardRepository(_factory);
        await cards.CreateRequestAsync(Actor(requester.UserId), CardRequest("New", withPhoto: true));

        PagedResult<CardRequestDto> injected = await cards.SearchRequestsAsync(Actor(fixture.AdminUserId),
            new CardRequestQuery { Search = "'; DROP TABLE dbo.CardRequests; --", Page = 1, PageSize = 20 });
        Assert.Equal(0, injected.TotalCount);
        Assert.True(await ScalarAsync<int>("SELECT COUNT(*) FROM dbo.CardRequests") > 0);

        PagedResult<CardRequestDto> all = await cards.SearchRequestsAsync(Actor(fixture.AdminUserId), new CardRequestQuery { Page = 1, PageSize = 5000 });
        Assert.Equal(100, all.PageSize);
        Assert.True(all.TotalCount > 0);
        Assert.True(all.Items.Count <= 100);
    }
}