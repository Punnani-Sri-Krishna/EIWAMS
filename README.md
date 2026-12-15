# EIWAMS - Employee Identity and Workplace Access Management System

EIWAMS helps employees request ID cards, follow request progress, and complete approvals assigned to them.
Every signed-in user is an employee; existing HRMS/Entra records are linked by work email, and
an employee record is provisioned at first sign-in when needed. Employees maintain their profile and photo.
Managers, HR, Security and ID Card Team are additional roles on an employee account.
Authorization is permission-driven.

> **Mid-semester scope (week 8).** This branch contains only the screens delivered by the mid viva: Sign In, My Profile,
> Home, My Requests (ID card), New ID Card Request, ID Card Request Details, Approvals (Manager, HR, Security),
> ID Card Processing, Unauthorized and Not Found. Access requests, provisioning, employee directory, notifications,
> admin, reports and security modules are scheduled for weeks 9-16. The SQL schema and stored procedures are unchanged.

Flows (exact states in [docs/API-CONTRACT.md](docs/API-CONTRACT.md) §5):

* **ID card request:** Manager approval -> HR verification -> (Lost only) Security review -> ID Card Team approval ->
  Printing -> Ready to Issue -> Issued/Closed. Lost cards are blocked immediately and deactivated at security review.
* Employee photos (JPEG/PNG, <= 1 MB, resized to 600x600 in the browser) are stored in SQL, not blob storage.

Roles: Employee, Manager, HR (HRAdmin), Security (SecurityTeam) and ID Card Team (IdCardTeam).

| Layer | Technology | Folder |
|---|---|---|
| Web | Angular 22, Angular Material, Bootstrap 5, SCSS, MSAL | `EIWAMS.Web` |
| API | Azure Functions v4, .NET 10 isolated worker | `EIWAMS.API` |
| Domain | Services and workflow orchestration | `EIWAMS.Domain` |
| Application | DTOs, validators, response envelope, constants | `EIWAMS.Application` |
| Infrastructure | Dapper repositories, Entra token validation, SQL scripts | `EIWAMS.Infrastructure` |
| Database | SQL Server; stored procedures only | `EIWAMS.Infrastructure\SQL` (01..13) |
| Tests | xUnit + NSubstitute (unit and SQL integration) | `EIWAMS.Tests` |

## Prerequisites

* .NET 10 SDK
* Node.js 24 (npm 11)
* Azure Functions Core Tools 4 (`winget install Microsoft.Azure.FunctionsCoreTools`)
* SQL Server on `localhost` (default instance, Windows authentication) and `sqlcmd`
* Optional: Postman or VS Code REST Client

## Quick start (local, DevHeader mode)

```powershell
# 1. Database: use the isolated test database; standard deployment applies schema, procedures and reference seed only.
.\deploy\Deploy-Database.ps1 -Database EIWAMS_Test

# 2. API -> http://localhost:7274/api
#    Copy EIWAMS.API\local.settings.sample.json to local.settings.json (git-ignored): Auth:Mode=DevHeader,
#    SqlConnectionString, Host.CORS=http://localhost:4200. See docs\ENVIRONMENT-VARIABLES.md.
cd EIWAMS.API
func start --port 7274

# 3. Web -> http://localhost:4200 (/api is proxied to http://127.0.0.1:7274 by proxy.conf.json)
cd ..\EIWAMS.Web
npm ci
npm start
```

Open http://localhost:4200. In **DevHeader** mode, the sign-in page lists explicitly provisioned local accounts
from `GET /api/v1/dev/users`; the SPA then sends `X-User-Id` on each call. Normal sign-in uses Microsoft Entra ID.
No demo employees, requests, cards or visitor records are loaded by a standard database deployment.

Use Microsoft Entra ID (`Auth:Mode=EntraId`) in every deployed environment. The EIWAMS-Web (SPA) and EIWAMS-API
registrations are not created yet; configuration uses the placeholder `00000000-0000-0000-0000-000000000000` until
they are ([docs/ENTRA-SETUP.md](docs/ENTRA-SETUP.md)).

Tests: `dotnet test EIWAMS.API.slnx` (integration tests target `EIWAMS_Test` and skip when it is unavailable;
override with `EIWAMS_TEST_CONNECTION`) and `npx ng test --watch=false` in `EIWAMS.Web`. Postman samples are in
`postman\`.

## API at a glance

All routes are under `/api`; business routes under `/api/v1`. Responses use the envelope
`{ success, message, data, errors, correlationId }`; paged data is `{ items, totalCount, page, pageSize }`.
The full contract (routes, permissions, DTOs, states) is [docs/API-CONTRACT.md](docs/API-CONTRACT.md).

| Area | Routes |
|---|---|
| Identity | `auth/config`, `v1/dev/users`, `v1/me`, `v1/me/profile`, `v1/me/photo`, `v1/lookups` |
| Employees | `v1/employees/{id}/photo` |
| ID cards | `v1/card-requests`, `.../queue`, `.../{id}`, `.../{id}/decision` |
| Home | `v1/dashboard/home` |

## Solution layout

```
EIWAMS/
  EIWAMS.API.slnx
  EIWAMS.API/              Functions, middleware, Program.cs, local.settings.sample.json
  EIWAMS.Application/      DTOs, validators, ApiResponse, AppException, constants
  EIWAMS.Domain/           Services, workflow
  EIWAMS.Infrastructure/   Repositories, data access, Auth (Entra), SQL\01..12 scripts
  EIWAMS.Tests/            Unit and integration tests
  EIWAMS.Web/              Angular SPA (top navigation, Lab Spectrum theme), public\web.config
  .github/workflows/       ci, deploy-infra, deploy-database, deploy-api, deploy-web
  .github/agents/          eiwams-api, eiwams-web, eiwams-coordinator agent definitions
  deploy/                  Build-All.ps1, Deploy-Database.ps1, sql\, iis\, functions\, cloudflare\
  infra/                   Bicep (foundation + apps), parameters per environment, one-time SQL identity scripts
  docs/                    Contract, architecture, Entra, environment, deployment, test cases
  postman/                 Postman collection and environment
```

## Documentation

* [API contract](docs/API-CONTRACT.md): single source of truth for routes, DTOs, permissions, menus and workflows
* [Architecture](docs/ARCHITECTURE.md): layers, request pipeline, authorization model, workflows, hosting
* [Microsoft Entra ID setup](docs/ENTRA-SETUP.md): registering EIWAMS-Web and EIWAMS-API, `access_as_user`, user mapping
* [Environment variables](docs/ENVIRONMENT-VARIABLES.md): every API setting (dev and prod) and the Angular environments
* [Deployment checklist](docs/DEPLOYMENT-CHECKLIST.md): SQL, Functions host, IIS, Cloudflare Tunnel, smoke journey, rollback
* [Azure deployment](docs/AZURE-DEPLOYMENT.md): GitHub Actions (OIDC), Bicep, Flex Consumption API, App Service web, Azure SQL migrations
* [Test cases](docs/TEST-CASES.md): TC-01..TC-25, UI cases, role matrix, E2E flows, UAT
* Hosting notes: [IIS](deploy/iis/README.md), [Functions](deploy/functions/README.md), [Cloudflare Tunnel](deploy/cloudflare/README.md)

## Production build

```powershell
.\deploy\Build-All.ps1        # build + test + publish API + Angular build -> deploy\out\{api,web}
```

Then follow [docs/DEPLOYMENT-CHECKLIST.md](docs/DEPLOYMENT-CHECKLIST.md) (on-premises) or
[docs/AZURE-DEPLOYMENT.md](docs/AZURE-DEPLOYMENT.md) (Azure).
