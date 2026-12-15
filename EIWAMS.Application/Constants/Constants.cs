namespace EIWAMS.Application.Constants;

public static class ConfigurationConstants
{
    public const string SqlConnectionString = "SqlConnectionString";

    public const string DefaultConnectionString = "ConnectionStrings:DefaultConnection";

    public const string AuthMode = "Auth:Mode";

    public const string AuthEntraTenantId = "Auth:Entra:TenantId";

    public const string AuthEntraClientId = "Auth:Entra:ClientId";

    public const string AuthEntraSpaClientId = "Auth:Entra:SpaClientId";

    public const string AuthEntraAudience = "Auth:Entra:Audience";

    public const string AuthEntraRequiredScope = "Auth:Entra:RequiredScope";

    public const string AuthEntraApiScope = "Auth:Entra:ApiScope";

    public const string AuthEntraRequiredGroupId = "Auth:Entra:RequiredGroupId";
}

public static class HttpConstants
{
    public const string UserIdHeader = "X-User-Id";

    public const string CorrelationIdHeader = "X-Correlation-Id";

    public const string ForwardedForHeader = "X-Forwarded-For";

    public const string AccessControlExposeHeadersHeader = "Access-Control-Expose-Headers";

    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    public static readonly string[] AnonymousFunctions = ["GetAuthConfig", "GetDevUsers"];

    // Authenticated-only functions: no permission code, but a valid active user is required (except anonymous ones).
    public static readonly string[] NoPermissionFunctions =
    [
        "GetAuthConfig", "GetDevUsers", "GetMe", "Me_GetProfile", "Me_UpdateProfile", "Me_GetPhoto", "Me_PutPhoto", "GetLookups",
    ];
}

public static class ApiMessages
{
    public const string Success = "Success";
    public const string Created = "Created successfully.";
    public const string Updated = "Updated successfully.";
    public const string Unauthenticated = "Authentication is required.";
    public const string InvalidUserHeader = "The X-User-Id header is missing or invalid.";
    public const string UnknownUser = "The user is unknown or inactive.";
    public const string Forbidden = "You do not have permission to perform this action.";
    public const string InvalidToken = "The access token is invalid or expired.";
    public const string DevHeaderNotAllowed = "The X-User-Id header is not accepted in this environment.";
    public const string AuthServiceUnavailable = "The identity provider is unavailable. Try again later.";
    public const string NotFound = "The requested resource was not found.";
    public const string ValidationFailed = "One or more validation errors occurred.";
    public const string InvalidRequestBody = "The request body is missing or is not valid JSON.";
    public const string InvalidQueryParameter = "Query parameter '{0}' has an invalid value.";
    public const string Duplicate = "A record with the same unique value already exists.";
    public const string ReferenceViolation = "The request references a record that does not exist or is still in use.";
    public const string Unexpected = "An unexpected error occurred. Quote the correlation id when contacting support.";
    public const string TooManyRequests = "Too many requests. Slow down and try again shortly.";
}

/// <summary>Permission codes (seeded in SQL) required by the HTTP functions in this build.</summary>
public static class Permissions
{
    public const string DashboardView = "Dashboard.View";
    public const string EmployeesViewAll = "Employees.ViewAll";
    public const string CardsView = "Cards.View";
    public const string CardsViewAll = "Cards.ViewAll";
    public const string CardsRequest = "Cards.Request";
    public const string CardsManagerApprove = "Cards.ManagerApprove";
    public const string CardsHrVerify = "Cards.HrVerify";
    public const string CardsSecurityReview = "Cards.SecurityReview";
    public const string CardsProcess = "Cards.Process";
    public const string ApprovalsTeam = "Approvals.Team";
}

/// <summary>Card and employee enumerations mirrored from the SQL CHECK constraints (01_Tables.sql), returned by v1/lookups.</summary>
public static class LookupValues
{
    public static readonly string[] EmployeeTypes = ["Permanent", "Contract", "Intern", "Vendor"];
    public static readonly string[] EmploymentStatuses = ["Active", "Inactive", "Exited"];
    public static readonly string[] CardTypes = ["Permanent", "Temporary"];
    public static readonly string[] CardStatuses = ["Requested", "Active", "Lost", "Blocked", "Damaged", "Expired", "Deactivated"];
    public static readonly string[] CardRequestTypes = ["New", "Lost", "Damaged", "Replacement", "Temporary"];
    public static readonly string[] CardRequestStatuses = ["PendingManager", "PendingHR", "PendingSecurity", "PendingIdCardTeam", "Printing", "ReadyToIssue", "Closed", "Rejected", "Cancelled"];
    public static readonly string[] CardRequestTypesOffered = ["New", "Lost", "Damaged"];
    public static readonly string[] CardRequestStages = ["Manager", "HR", "Security", "IdCardTeam"];
    public static readonly string[] CardRequestActions = ["Approve", "Reject", "Verify", "MarkPrinted", "Issue", "Cancel"];
    public static readonly string[] DamagedReasons = ["Scratched", "Broken", "RfidNotWorking", "CardExpired", "PhotoNotVisible"];
    public static readonly string[] BloodGroups = ["A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-"];
}

public static class StoredProcedures
{
    public const string UserGetContext = "dbo.usp_User_GetContext";
    public const string UserResolveEntra = "dbo.usp_User_ResolveEntra";
    public const string UserListForSwitch = "dbo.usp_User_ListForSwitch";
    public const string LookupGetAll = "dbo.usp_Lookup_GetAll";
    public const string MeGetProfile = "dbo.usp_Me_GetProfile";
    public const string MeUpdateProfile = "dbo.usp_Me_UpdateProfile";
    public const string MeGetPhoto = "dbo.usp_Me_GetPhoto";
    public const string MePutPhoto = "dbo.usp_Me_PutPhoto";
    public const string EmployeeGetPhoto = "dbo.usp_Employee_GetPhoto";

    public const string CardRequestSearch = "dbo.usp_CardRequest_Search";
    public const string CardRequestCreate = "dbo.usp_CardRequest_Create";
    public const string CardRequestDecide = "dbo.usp_CardRequest_Decide";
    public const string CardRequestQueue = "dbo.usp_CardRequest_Queue";
    public const string CardRequestGet = "dbo.usp_CardRequest_Get";

    public const string DashboardHome = "dbo.usp_Dashboard_Home";
}