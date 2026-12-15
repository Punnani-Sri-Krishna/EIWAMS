# EIWAMS shared implementation contract

Single source of truth shared by the API, Web, and DevOps work streams (v2: revised ID card / access flow). Change it only through the coordinator, and keep
the API, SQL, and Angular code in sync with it.

> **Scope of this build (Week 8, mid-semester review).** The API exposes only sign-in, the employee profile and photo,
> lookups, the home dashboard, and the ID card request workflow (raise, My requests, detail, Manager/HR/Security
> approvals, ID Card Processing). Access requests and provisioning, team requests, the employee directory and
> management, notifications, administration (users/roles, departments, locations), audit screens, the physical card
> lifecycle and security/visitor modules are scheduled for weeks 9–16 and are not exposed by the API. The SQL schema and
> stored procedures already contain those modules and are deployed unchanged.

## 1. Solution layout

```
EIWAMS/
  EIWAMS.API.slnx
  EIWAMS.API/              Azure Functions v4, .NET 10 isolated (port 7274). Functions\, Middleware\, Helpers\, Program.cs
  EIWAMS.Application/      Models\DTOs\<Module>\, Constants\, Common\ (ApiResponse, AppException, ErrorType, PagedResult), Validators\, Abstractions\
  EIWAMS.Domain/           Services\Interfaces\, Services\Implementations\
  EIWAMS.Infrastructure/   Repositories\Interfaces\, Repositories\Implementations\, DataAccessLayer\ (IDbConnectionFactory, SqlDbConnectionFactory, RepositoryBase), Auth\ (Entra), SQL\01..NN_*.sql
  EIWAMS.Tests/            xUnit + NSubstitute: Unit\, Integration\ (EIWAMS_Test database, skippable)
  EIWAMS.Web/              Angular 22 SPA (port 4200, /api proxied to http://127.0.0.1:7274)
  .github/workflows/       ci.yml, deploy-api.yml, deploy-database.yml, deploy-infra.yml, deploy-web.yml
  .github/agents/          eiwams-api, eiwams-web, eiwams-coordinator agent definitions
  deploy/  infra/  docs/  postman/
```

Reference implementation: `DLQTS\` (read-only, to be deleted later). Never reference, copy-link, or modify DLQTS files.
Copy patterns, not names: everything is `EIWAMS`.

Stack: Angular + Angular Material + Bootstrap 5 + SCSS + MSAL; Azure Functions (.NET 10 isolated);
Dapper; SQL Server stored procedures only (no EF Core, no inline SQL); Microsoft Entra ID; DB-driven roles/permissions
with a permission-driven UI.
Out of scope (do not build): email/SMTP, mail templates, reminder/escalation engines, blob/storage queues, file upload management (the only binary data is the employee photo,
stored in SQL `VARBINARY` and sent as base64 JSON, see §5.5),
service bus/event bus, Redis, background jobs/timers, Hangfire, SignalR, microservices.

## 2. Local environment

| Item | Value |
|---|---|
| SQL Server | `localhost` (default instance, Windows auth) |
| Databases | `EIWAMS` (app), `EIWAMS_Test` (integration tests) |
| Connection | `Server=localhost;Database=EIWAMS;Integrated Security=True;Encrypt=True;TrustServerCertificate=True` |
| API | `http://localhost:7274/api` (`func start --port 7274`) |
| Web | `http://localhost:4200`, `proxy.conf.json` maps `/api` to `http://127.0.0.1:7274` |
| Auth (local) | `Auth:Mode=DevHeader`, SPA sends `X-User-Id` |

`EIWAMS.API\local.settings.json` (git-ignored) and `local.settings.sample.json` (committed) use the DLQTS keys:
`Auth:Mode`, `Auth:Entra:TenantId`, `Auth:Entra:ClientId`, `Auth:Entra:SpaClientId`, `Auth:Entra:Audience`,
`Auth:Entra:RequiredScope` (`access_as_user`), `Auth:Entra:ApiScope`, `Auth:Entra:RequiredGroupId`, `SqlConnectionString`,
`Host.CORS=http://localhost:4200`. EIWAMS Entra IDs are placeholders `00000000-0000-0000-0000-000000000000` until registered.

The existing `EIWAMS` database contains a throw-away sample `dbo.Employees (Id, Name, Email)`. Script `01` drops it
when it lacks the `EmployeeNumber` column.

## 3. HTTP conventions

* Routes: `auth/config` (anonymous), `v1/dev/users` (anonymous, DevHeader only), every business route under `v1/...`.
* Envelope: `{ success, message, data, errors?, correlationId? }`. Paged data: `{ items, totalCount, page, pageSize }`.
  Query `page` (default 1) and `pageSize` (default 20, max 100), optional `search`, `sortBy`, `sortDir`.
* JSON is camelCase. Timestamps are UTC ISO 8601 with the `Utc` suffix in names. Dates are `yyyy-MM-dd`.
* Concurrency: mutable rows expose `version` (base64 rowversion). Updates send it back; stale returns 409.
* Errors: 400 validation, 401 unauthenticated, 403 forbidden, 404 not found/concealed, 409 conflict/duplicate/invalid
  transition, 422 business rule, 429 rate limit, 500 generic. SQL `THROW 50400/50403/50404/50409/50422` map to these.
  2601/2627 map to 409, 547 to 400.
* Headers: `Authorization: Bearer` (EntraId) or `X-User-Id` (DevHeader), and `X-Correlation-Id` (client or generated,
  echoed back).
* Card UIDs are never returned in full. Lists return `maskedCardUid` (`****` + last 4).
* Every mutating stored procedure takes `@ActorUserId, @CorrelationId, @IpAddress`, writes `AuditLogs`, and writes in-app
  `Notifications` in the same transaction where applicable.

## 4. Employees, roles and navigation

Every signed-in identity has an employee record. Entra sign-in links to an existing active employee by work email; if
none exists, the employee is provisioned from the Entra claims. Employee creation and HR onboarding remain outside the
EIWAMS UI. An employee can hold multiple workflow roles.

Assignable roles are `Employee` (always present), `Manager`, `HRAdmin` (labelled HR), `SecurityHead`, `SecurityTeam`
(labelled Security), `IdCardTeam`, `AccessControlTeam`, and `SystemAdmin`. Reception, Auditor and FacilityAdmin are
retired; former FacilityAdmin grants move to AccessControlTeam. Role and reference administration is scheduled for
weeks 9–16. The SQL seed is the source of truth for individual permission grants.

Permission codes enforced by the API in this build (the SQL seed also contains the codes of the later modules):

| Module | Codes |
|---|---|
| Dashboard | `Dashboard.View` |
| Employees | `Employees.ViewAll` (employee photo for reviewers; raising a card request for another employee) |
| Cards | `Cards.View`, `Cards.ViewAll`, `Cards.Request`, `Cards.ManagerApprove`, `Cards.HrVerify`, `Cards.SecurityReview`, `Cards.Process` |
| Approvals | `Approvals.Team` (read a direct report's card request) |

Role grants are maintained by the SQL seed. Card-related grants:

| Role | Grants |
|---|---|
| Employee | Self-service profile and ID card requests |
| Manager | Employee grants plus manager-stage card approvals |
| HRAdmin | Employee grants plus HR card verification |
| SecurityHead, SecurityTeam | Employee grants plus security-stage card review |
| IdCardTeam | ID card processing queue |
| AccessControlTeam | No card permissions (access modules, weeks 9–16) |
| SystemAdmin | All application permissions |

Automatic role grants (in `usp_User_ResolveEntra` and `usp_Employee_Sync`): every user linked to an Active employee
holds `Employee`; a user whose employee has at least one Active direct report (`Employees.ManagerEmployeeId`) is granted
`Manager`. Roles are only added automatically, never removed automatically.

Facility scope: `Users.AllFacilities` bit plus `UserFacilityScopes(UserId, LocationId)`. A scope on a parent location covers
all descendants (`fn_UserCanAccessLocation`); card request visibility and stage actions re-check it in the stored
procedures.

### Menus

The SPA computes the **top navigation** from the signed-in employee's permissions and roles. It does not use a menu
catalog endpoint. The navigation is Home; Requests (New ID card request, My requests); an Approvals hub with only the
card queues the employee can action (Manager, HR, Security); ID Card Processing; and the profile/sign-out menu.

| Area | Entry | Access |
|---|---|---|
| Home | Dashboard | `Dashboard.View` |
| Requests | New ID card request, My requests | `Cards.Request`, `Cards.View` |
| Approvals | Manager / HR / Security card queues | `Cards.ManagerApprove`, `Cards.HrVerify`, `Cards.SecurityReview` |
| ID Card Processing | Processing queue | `Cards.Process` |
| Profile | My profile and sign out | Authenticated employee |

### Test data

The standard seed contains roles, permissions and reference data only. It does not create sample employees or
workflow records. Integration tests provision isolated employees and requests in `EIWAMS_Test`.

## 5. Workflows

### 5.1 Card request (v2)

Types stored: `New`, `Lost`, `Damaged`, `Replacement`, `Temporary`. The UI and `POST v1/card-requests` accept only
`New`, `Lost`, `Damaged` (others return 400). Statuses (exact strings; replace the CHECK constraint):

| Status | Stage key | UI label | Chip tone | Open? |
|---|---|---|---|---|
| `PendingManager` | `Manager` | Pending Manager | warning | yes |
| `PendingHR` | `HR` | HR Verification | warning | yes |
| `PendingSecurity` | `Security` | Security Review | warning | yes |
| `PendingIdCardTeam` | `IdCardTeam` | ID Card Team | warning | yes |
| `Printing` | `IdCardTeam` | Printing | info (teal) | yes |
| `ReadyToIssue` | `IdCardTeam` | Ready to Issue | info (teal) | yes |
| `Closed` | - | Issued | success | no |
| `Rejected` | - | Rejected | danger | no |
| `Cancelled` | - | Cancelled | neutral | no |

Data migration (guarded, idempotent): `Submitted -> PendingManager`, `VerificationPending -> PendingHR`,
`Approved -> Printing`, `Issued -> Closed`; `Rejected`/`Cancelled` unchanged.

Flow: `PendingManager -> PendingHR -> [Lost only: PendingSecurity] -> PendingIdCardTeam -> Printing -> ReadyToIssue -> Closed`.

Actions (exact strings, body of `POST v1/card-requests/{id}/decision` is `{ action, comments, version }`):

| From status | Actor (re-checked in SP) | action | To status | Side effects |
|---|---|---|---|---|
| PendingManager | the employee's manager's active user; if none, any active holder of `Cards.ManagerApprove`; SystemAdmin always | `Approve` | PendingHR | |
| PendingManager | same | `Reject` | Rejected | |
| PendingHR | `Cards.HrVerify` | `Verify` | PendingSecurity (Lost) / PendingIdCardTeam (others) | |
| PendingHR | `Cards.HrVerify` | `Reject` | Rejected | |
| PendingSecurity | `Cards.SecurityReview` | `Approve` | PendingIdCardTeam | old card -> `Deactivated` (permanent) |
| PendingSecurity | `Cards.SecurityReview` | `Reject` | Rejected | old card stays `Blocked` |
| PendingIdCardTeam | `Cards.Process` | `Approve` | Printing | |
| PendingIdCardTeam | `Cards.Process` | `Reject` | Rejected | |
| Printing | `Cards.Process` | `MarkPrinted` | ReadyToIssue | new `RFIDCards` row: `Status=Requested`, `CardType=Permanent`, generated UID (16 upper-case hex chars from `NEWID()`), `CardRequestId` set; `CardRequests.NewCardId` set |
| ReadyToIssue | `Cards.Process` | `Issue` | Closed | new card -> `Active`, `IssuedAtUtc = ActivatedAtUtc = now`, `ExpiresAtUtc = now + 3 years`; Lost/Damaged old card -> `Deactivated` if not already; `ClosedAtUtc = now` |
| PendingManager, PendingHR | requester (`RequestedByUserId`) or the employee's own user | `Cancel` | Cancelled | |

Rules and errors (SQL `THROW` number -> HTTP):

| Rule | Error |
|---|---|
| `action` not valid for the current status | 50409 -> 409 "Action '<a>' is not allowed in status '<s>'." |
| caller is not an actor for the current stage | 50403 -> 403 |
| self-approval: caller's linked employee = request employee (all actions except `Cancel`) | 50403 -> 403 "You cannot act on your own request." |
| `Reject` without comments (1..1000 chars after trim) | 400 (validator) |
| `comments` > 1000 chars | 400 |
| stale `version` | 50409 -> 409 |
| request not visible to caller | 50404 -> 404 |
| create: an open request already exists for the employee | 50409 -> 409 "An open card request already exists." |
| create `New`: employee already has an `Active` card | 50409 -> 409 |
| create `Lost`: no `Active` or `Blocked` card | 50422 -> 422 |
| create `Damaged`: no `Active` card | 50422 -> 422 |
| create `New` without photo when the employee has no `EmployeePhotos` row | 50422 -> 422 "A photo is required for a new ID card." |
| employee not Active | 50422 -> 422 |

Create side effects: status `PendingManager`; contact snapshot columns stored on `CardRequests` and written back to the
`Employees` profile; photo (if supplied) upserted into `EmployeePhotos`; for `Lost` the old card is immediately `Blocked`
(BR-03, `BlockReason = 'Reported lost: <requestNumber>'`); `OldCardId` = the Active card (Damaged) or Active/Blocked card
(Lost); `requestNumber` format unchanged (`CR-yyyy-nnnnn`).

Every create and transition writes a `CardRequestHistory` row (`HistoryId, CardRequestId, FromStatus (NULL on create),
ToStatus, Action ('Submit' on create), Comments, ActorUserId, CreatedAtUtc`), an `AuditLogs` row (entityType
`CardRequest`, action `CardRequest.<Action>`, e.g. `CardRequest.Submit`, `CardRequest.MarkPrinted`) and `Notifications`
(type `CardRequest`, route `/cards/requests/{id}`): the requester on every transition, plus the next-stage actors on
entering PendingManager (manager user, else all `Cards.ManagerApprove` holders), PendingHR (`Cards.HrVerify`),
PendingSecurity (`Cards.SecurityReview`), PendingIdCardTeam (`Cards.Process`). ReadyToIssue notifies the requester
"Your ID card is ready for collection".

`availableActions` (computed by the detail SP for the caller, in this order, only the applicable ones):
1. Primary stage action (`Approve` for PendingManager/PendingSecurity/PendingIdCardTeam, `Verify` for PendingHR,
   `MarkPrinted` for Printing, `Issue` for ReadyToIssue) — when the caller is an actor of the current stage and not the
   request's employee.
2. `Reject` — same condition, statuses PendingManager, PendingHR, PendingSecurity, PendingIdCardTeam.
3. `Cancel` — caller is the requester or the employee's user and status is PendingManager or PendingHR.
Terminal statuses return `[]`.

Stepper (web computes it from `requestType` + `status` + `history`): New/Damaged/Replacement/Temporary:
`Submitted, Manager, HR, ID Card Team, Printing, Ready to Issue, Issued`; Lost: `Submitted, Manager, HR, Security,
ID Card Team, Printing, Ready to Issue, Issued`. Steps before the current one are done; Rejected/Cancelled mark the
step where it stopped.

### 5.2–5.4 Card lifecycle, access requests, employee lifecycle

Deferred to weeks 9–16 (not exposed by this API). The card lifecycle is touched only by the card request workflow in
§5.1 (MarkPrinted creates the card, Issue activates it, Lost blocks the old card).

### 5.5 Identity, profile and photos

* JIT provisioning (`usp_User_ResolveEntra`): match an existing user by Entra object ID or email. If an active
  employee matches by work email, link the user; otherwise provision an employee from Entra claims. The linked user
  receives the required `Employee` role (and `Manager` when the employee has active direct reports), and the
  provisioning action is audited. Employee onboarding remains outside EIWAMS.
* New `Employees` columns (guarded, all NULL): `Designation NVARCHAR(100)`, `MobileNumber NVARCHAR(20)`,
  `Address NVARCHAR(400)`, `BloodGroup NVARCHAR(5)` (CHECK in BloodGroups or NULL), `EmergencyContactName NVARCHAR(150)`,
  `EmergencyContactNumber NVARCHAR(20)`. The same five contact columns are added to `CardRequests` as a snapshot.
* Photos: table `dbo.EmployeePhotos (EmployeeId INT PK FK Employees, ContentType NVARCHAR(50) CHECK IN
  ('image/jpeg','image/png'), Photo VARBINARY(MAX) NOT NULL CHECK (DATALENGTH(Photo) <= 1048576), SizeBytes INT NOT NULL,
  UploadedAtUtc DATETIME2 NOT NULL, UploadedByUserId INT NULL)`. **Stored in SQL only; no blob storage.** Transported as
  JSON `{ photoContentType, photoBase64 }`: raw base64 (an optional `data:image/...;base64,` prefix is stripped
  server-side), decoded size 1..1,048,576 bytes, content type `image/jpeg` or `image/png`, and the decoded bytes must start
  with the matching signature (JPEG `FF D8 FF`, PNG `89 50 4E 47`); otherwise 400. `photoBase64` and
  `photoContentType` are both present or both absent. The web resizes/crops to a square of at most 600x600 JPEG
  (quality 0.85) before upload. Photo bytes are never written to AuditLogs (audit stores only size and content type).
* Validation formats: `mobileNumber` / `emergencyContactNumber` match `^\+?[0-9][0-9 -]{6,19}$`; `address` <= 400;
  `emergencyContactName` <= 150; `bloodGroup` in BloodGroups.

### 5.6 Enumerations (exact strings; all returned by `v1/lookups`)

| Lookup key | Values |
|---|---|
| `cardRequestTypes` | `New, Lost, Damaged, Replacement, Temporary` |
| `cardRequestTypesOffered` | `New, Lost, Damaged` |
| `cardRequestStatuses` | `PendingManager, PendingHR, PendingSecurity, PendingIdCardTeam, Printing, ReadyToIssue, Closed, Rejected, Cancelled` |
| `cardRequestStages` | `Manager, HR, Security, IdCardTeam` |
| `cardRequestActions` | `Approve, Reject, Verify, MarkPrinted, Issue, Cancel` |
| `damagedReasons` | `Scratched, Broken, RfidNotWorking, CardExpired, PhotoNotVisible` |
| `bloodGroups` | `A+, A-, B+, B-, AB+, AB-, O+, O-` |
| `employeeTypes` | `Permanent, Contract, Intern, Vendor` |
| `employmentStatuses` | `Active, Inactive, Exited` |
| `cardTypes` | `Permanent, Temporary` |
| `cardStatuses` | `Requested, Active, Lost, Blocked, Damaged, Expired, Deactivated` |

## 6. Endpoints and DTOs

All payload names below are JSON (camelCase). `P<>` means a paged envelope. **Function** is the Azure Function name
(the key of the permission map). Existing functions keep their names; v2 functions use `Module_Action` names. The
permission map supports an "authenticated only" entry (as for `GetMe`). Route constraints: every `{id}` is numeric
(`{id:int}` for employees, `{id:long}` for card requests) so that the literal segment `v1/card-requests/queue` never
binds to `{id}`. Unmapped functions are denied (fail closed).

This build exposes exactly 15 functions: GetAuthConfig, GetDevUsers, GetMe, Me_GetProfile, Me_UpdateProfile,
Me_GetPhoto, Me_PutPhoto, GetLookups, Employees_GetPhoto, SearchCardRequests, CardRequests_Queue, CardRequests_Get,
CreateCardRequest, CardRequests_Decide and Dashboard_Home.

### Identity, profile and lookups
| Method | Route | Function | Permission | Body / query -> data |
|---|---|---|---|---|
| GET | `auth/config` | GetAuthConfig | anonymous | -> `{ mode, tenantId, spaClientId, apiScope, authority }` |
| GET | `v1/dev/users` | GetDevUsers | anonymous (DevHeader only, else 404) | -> `[{ userId, displayName, email, roles }]` |
| GET | `v1/me` | GetMe | authenticated | -> `MeDto` |
| GET | `v1/me/profile` | Me_GetProfile | authenticated | -> `MyProfileDto` (404 when the user has no employee link) |
| PUT | `v1/me/profile` | Me_UpdateProfile | authenticated | `UpdateMyProfileRequest` -> `MyProfileDto` (audited `Employee.ProfileUpdate`) |
| GET | `v1/me/photo` | Me_GetPhoto | authenticated | -> `PhotoDto` (404 when no photo or no employee link) |
| PUT | `v1/me/photo` | Me_PutPhoto | authenticated | `{ photoContentType, photoBase64 }` -> `PhotoInfoDto` (audited `Employee.PhotoUpdate`) |
| GET | `v1/lookups` | GetLookups | authenticated | -> `LookupsDto` |

`MeDto`: `userId, displayName, email, employeeId, employeeNumber, designation, departmentName, managerName, managerEmail,
locationName, hasPhoto, roles: string[], permissions: string[], allFacilities, facilityIds: number[]` (employee fields are
`null` and `hasPhoto=false` when the user has no employee link).

`MyProfileDto`: `{ employeeId: number, employeeNumber: string, fullName: string, workEmail: string|null, designation:
string|null, departmentName: string|null, managerName: string|null, managerEmail: string|null, locationName: string|null,
employmentStatus: string, joinDate: 'yyyy-MM-dd'|null, mobileNumber: string|null, address: string|null, bloodGroup:
string|null, emergencyContactName: string|null, emergencyContactNumber: string|null, hasPhoto: boolean, activeCard:
{ cardId: number, maskedUid: string, status: string, issuedAtUtc: string|null, expiresAtUtc: string|null } | null }`.
`activeCard` is the employee's `Active` card, else the most recent `Blocked` card, else `null`.

`UpdateMyProfileRequest`: `{ mobileNumber: string|null, address: string|null, bloodGroup: string|null,
emergencyContactName: string|null, emergencyContactNumber: string|null }` — contact details only, all five fields are
written (null clears), validated per §5.5; no `version` (last write wins).

`PhotoDto`: `{ contentType: 'image/jpeg'|'image/png', photoBase64: string, sizeBytes: number, uploadedAtUtc: string }`.
`PhotoInfoDto`: `{ hasPhoto: true, contentType, sizeBytes, uploadedAtUtc }`.

`LookupsDto`: `{ departments:[{id,code,name}], locations:[{id,code,name,locationType,parentLocationId,isRestricted}],
employees:[{id,name,employeeNumber}], users:[{id,name}], employeeTypes,
employmentStatuses, cardTypes, cardStatuses, cardRequestTypes, cardRequestTypesOffered, cardRequestStatuses,
cardRequestStages, cardRequestActions, damagedReasons, bloodGroups }` (enumerations are `string[]`, values per §5.6).

### Employee photo (card reviewers)
| Method | Route | Function | Permission | Body / query -> data |
|---|---|---|---|---|
| GET | `v1/employees/{id}/photo` | Employees_GetPhoto | Cards.Process, Cards.HrVerify, Cards.SecurityReview, Cards.ManagerApprove, Employees.ViewAll | -> `PhotoDto` (404 when none; `Cards.ManagerApprove`-only callers see direct reports only) |

### Card requests (v2)
| Method | Route | Function | Permission | Body / query -> data |
|---|---|---|---|---|
| GET | `v1/card-requests` | SearchCardRequests | Cards.View | `mine, status, requestType, employeeId, search, page, pageSize` -> `P<CardRequest>` (`mine=true`: requests for the caller's employee or raised by the caller; without `Cards.ViewAll` the result is always limited to `mine`) |
| GET | `v1/card-requests/queue` | CardRequests_Queue | Cards.ManagerApprove, Cards.HrVerify, Cards.SecurityReview, Cards.Process | `stage` (required: `Manager`, `HR`, `Security`, `IdCardTeam`), `search, page, pageSize` -> `P<CardRequest>` |
| GET | `v1/card-requests/{id}` | CardRequests_Get | Cards.View, Cards.ViewAll, Cards.ManagerApprove, Cards.HrVerify, Cards.SecurityReview, Cards.Process, Approvals.Team | -> `CardRequestDetail` |
| POST | `v1/card-requests` | CreateCardRequest | Cards.Request | `CreateCardRequestRequest` -> `CardRequestDetail` |
| POST | `v1/card-requests/{id}/decision` | CardRequests_Decide | Cards.Request, Cards.ManagerApprove, Cards.HrVerify, Cards.SecurityReview, Cards.Process | `{ action, comments, version }` -> `CardRequestDetail` |

Stage-level authorization is re-checked in the SP per §5.1.

Queue semantics (`CardRequests_Queue`): the caller must hold the stage permission (`Manager`→`Cards.ManagerApprove`,
`HR`→`Cards.HrVerify`, `Security`→`Cards.SecurityReview`, `IdCardTeam`→`Cards.Process`), else 403. Returns only
requests on which the caller has a primary action (`availableActions` non-empty excluding `Cancel`): `Manager` =
PendingManager where the caller is the assigned manager/fallback/SystemAdmin; `HR` = PendingHR; `Security` =
PendingSecurity; `IdCardTeam` = PendingIdCardTeam, Printing and ReadyToIssue. Own requests are excluded. Ordered by
`requestedAtUtc` ascending (oldest first). `search` matches requestNumber, employee name/number.

Detail visibility (`CardRequests_Get`; otherwise 404): the employee's user or the requester; the assigned manager
(or `Approvals.Team` holder whose direct report it is); any holder of `Cards.ViewAll`, `Cards.HrVerify`,
`Cards.SecurityReview`, `Cards.Process`; SystemAdmin.

`CreateCardRequestRequest`: `{ employeeId?: number, requestType: 'New'|'Lost'|'Damaged', reason: string|null,
mobileNumber: string, address: string, bloodGroup: string, emergencyContactName: string, emergencyContactNumber: string,
photoBase64?: string|null, photoContentType?: string|null }`. `employeeId` omitted = caller's linked employee (no link
-> 422); a different `employeeId` requires `Employees.ViewAll` (else 403). `reason`: New optional (<= 500); Lost
required free text 5..500 chars; Damaged required, one of `damagedReasons`. All five contact fields are required here
(validated per §5.5). Photo rules per §5.5; required for New when the employee has no photo (422).

`CardRequest` (list/queue item): `{ cardRequestId, requestNumber, requestType, employeeId, employeeNumber, employeeName,
designation, departmentName, managerName, reason, status, currentStage ('Manager'|'HR'|'Security'|'IdCardTeam'|null),
oldCardId, oldMaskedCardUid, newCardId, newMaskedCardUid, requestedByUserId, requestedByName, requestedAtUtc,
updatedAtUtc, closedAtUtc, lastActionByName, lastActionAtUtc, lastComments, hasPhoto, version }`.

`CardRequestDetail` = `CardRequest` + `{ workEmail, locationName, mobileNumber, address, bloodGroup,
emergencyContactName, emergencyContactNumber, availableActions: string[], history: CardRequestHistoryItem[] }`
(contact fields are the request snapshot). `CardRequestHistoryItem`: `{ historyId, fromStatus: string|null, toStatus,
action, comments: string|null, actorUserId, actorName, createdAtUtc }`, ordered by `createdAtUtc` ascending.

### Home dashboard (v2)
| Method | Route | Function | Permission | Data |
|---|---|---|---|---|
| GET | `v1/dashboard/home` | Dashboard_Home | Dashboard.View | -> `HomeDashboardDto` |

`HomeDashboardDto` — every key is always present; a section is `null` when the caller lacks its permission:

```
{
  myRequests: { open: number, closed: number, recent: HomeWorkItem[] },   // always present; caller's own requests, recent = newest 5
  pendingManager:  QueueSummary | null,  // Cards.ManagerApprove: card PendingManager actionable by caller
  pendingHr:       QueueSummary | null,  // Cards.HrVerify: card PendingHR
  pendingSecurity: QueueSummary | null,  // Cards.SecurityReview: card PendingSecurity
  pendingIdCard:   QueueSummary | null   // Cards.Process: card PendingIdCardTeam + Printing + ReadyToIssue
}
QueueSummary = { count: number, route: string, top: HomeWorkItem[] }       // top = oldest 5
HomeWorkItem = { requestKind: 'Card', requestId, requestNumber, requestType, employeeName, employeeNumber,
                 status, currentStage, submittedAtUtc, route }
```

Section routes: pendingManager `/approvals/manager`, pendingHr `/approvals/hr`, pendingSecurity `/approvals/security`,
pendingIdCard `/approvals/id-card` (the SPA redirects it to `/id-card-processing`). Item routes `/cards/requests/{id}`.
`open` counts card requests not in `Closed/Rejected/Cancelled`; `closed` counts the rest. `usp_Dashboard_Home` also
returns sections for the later modules (access review, provisioning, team requests, reports); the API ignores them.

## 7. UI and theme

* **Top navigation only** (no side nav). Home; Requests (New ID card request, My requests); permission-driven
  Approvals hub (Manager, HR, Security card queues); ID Card Processing. The employee profile/sign-out menu is on the
  right. Navigation is computed by the SPA from permissions and roles.
* Scientific palette ("Lab Spectrum"): primary deep ocean `#0B3C5D`, secondary teal `#0FA3B1`, accent cyan `#3DDCF2`,
  violet highlight `#5B5BD6`, success `#1B998B`, warning `#F2A541`, danger `#D7263D`, surface `#F4F8FB`, ink `#10212E`.
  App bar gradient `linear-gradient(90deg,#0B3C5D,#0E6E83 60%,#0FA3B1)`. Font: Inter / Roboto. Tabular data uses
  `font-variant-numeric: tabular-nums`. Status chips use the colour plus icon and text (not colour alone);   tones per §5.1.
* Consistent page header, cards, spacing; forms use a 2-column responsive grid (1 column below `md`); mobile
  responsive with no horizontal overflow; 0 console errors.
* Every screen handles loading, empty, error (with correlationId), validation, and success states.

### Pages and routes

| Route | Page | Data |
|---|---|---|
| `/login` | Sign in (MSAL, or DevHeader user picker locally) | `auth/config`, `v1/dev/users`, `v1/me` |
| `/dashboard` | Home: employee summary, Request ID card action, recent requests and role-specific pending queues | `v1/dashboard/home` |
| `/profile` | My profile and photo | `v1/me/profile`, `v1/me/photo` |
| `/cards/requests/new` | Raise an ID card request | `v1/me/profile`, `v1/me/photo`, `v1/lookups`, `POST v1/card-requests` |
| `/my-requests` | Employee's ID card requests | `v1/card-requests?mine=true` |
| `/cards/requests/:id` | Request detail, stage progress, reviewer photo and available actions | `v1/card-requests/{id}`, `v1/employees/{id}/photo`, `POST v1/card-requests/{id}/decision` |
| `/approvals/manager`, `/approvals/hr`, `/approvals/security` | Card approval queues | `v1/card-requests/queue?stage=Manager|HR|Security` |
| `/id-card-processing` | ID card processing queue | `v1/card-requests/queue?stage=IdCardTeam` |

Scheduled for weeks 9–16 (not in this build): access requests and provisioning, team requests, employee directory,
notifications, administration (employees & roles, locations, departments), audit and reports, card inventory, RFID
monitoring, violations, incidents, blacklist and visitors. Employee creation remains in HRMS/Entra.