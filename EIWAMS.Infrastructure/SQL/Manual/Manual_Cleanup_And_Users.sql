/*=====================================================================
  EIWAMS - Manual_Cleanup_And_Users.sql
  Run by hand in SSMS. NOT part of the numbered deployment scripts
  (Deploy-Database.ps1 / Invoke-DbMigrations.ps1 only pick NN_*.sql
  from the parent SQL folder).

  Highlight ONE section at a time and press Execute (F5).

    SECTION 1  Wipe ALL business data (users, employees, cards, requests,
               access, visitors, logs, locations, departments, readers).
               KEEPS: Roles, Permissions, RolePermissions, Menus,
               MenuPermissions, SystemSettings (the app needs them).
    SECTION 2  (optional) Create a department and a location.
    SECTION 3  Create a user + employee + roles.
    SECTION 4  Add / remove a role for an existing user.
    SECTION 5  Assign department, location and manager to an employee.
    SECTION 6  Deactivate / reactivate / hard-delete one employee.
    SECTION 7  Check queries.

  Sign-in rule (Entra mode): the Email below MUST equal the email / UPN
  of the Microsoft account. On first sign-in the app links the account
  (EntraObjectId) to this row by email. Leave EntraObjectId NULL.
=====================================================================*/


/*=====================================================================
  SECTION 1 - WIPE ALL DATA
  Set @Confirm = 1 to really delete. Runs in one transaction.
=====================================================================*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Confirm BIT = 0;   -- <<< change to 1 to execute the wipe

IF DB_NAME() LIKE N'%prod%' THROW 50400, N'Refusing to wipe a production database.', 1;
IF @Confirm <> 1
BEGIN
    PRINT N'Nothing deleted. Database = ' + DB_NAME() + N'. Set @Confirm = 1 to wipe.';
END
ELSE
BEGIN
    DECLARE @WasAuditTriggerEnabled BIT = 0;
    DECLARE @WasAccessTriggerEnabled BIT = 0;
    DECLARE @WasEmployeeHistoryTriggerEnabled BIT = 0;

    SELECT @WasAuditTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_AuditLogs_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.AuditLogs');
    SELECT @WasAccessTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_AccessLogs_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.AccessLogs');
    SELECT @WasEmployeeHistoryTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_EmployeeHistory_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.EmployeeHistory');

    BEGIN TRY
    BEGIN TRAN;

    -- Skip triggers absent from older schemas and preserve prior disabled states.
    IF @WasAuditTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_AuditLogs_AppendOnly ON dbo.AuditLogs;
    IF @WasAccessTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_AccessLogs_AppendOnly ON dbo.AccessLogs;
    IF @WasEmployeeHistoryTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_EmployeeHistory_AppendOnly ON dbo.EmployeeHistory;

    -- Children first
    DELETE dbo.Notifications;
    DELETE dbo.AuditLogs;
    DELETE dbo.IncidentNotes;
    UPDATE dbo.AccessViolations SET IncidentId = NULL;
    DELETE dbo.SecurityIncidents;
    DELETE dbo.AccessViolations;
    DELETE dbo.AccessLogs;
    DELETE dbo.Blacklist;
    DELETE dbo.VisitorPasses;
    DELETE dbo.Visitors;
    DELETE dbo.AccessRequestApprovalAssignees;
    DELETE dbo.AccessRequestApprovals;
    DELETE dbo.AccessPermissions;
    DELETE dbo.AccessRequests;
    DELETE dbo.ControllerCommands;
    DELETE dbo.CardRequestHistory;
    UPDATE dbo.RFIDCards SET ReplacedByCardId = NULL, CardRequestId = NULL;
    UPDATE dbo.CardRequests SET OldCardId = NULL, NewCardId = NULL;
    DELETE dbo.CardRequests;
    DELETE dbo.RFIDCards;
    DELETE dbo.EmployeePhotos;
    DELETE dbo.EmployeeHistory;

    -- Employees / users / reference data
    UPDATE dbo.Employees SET ManagerEmployeeId = NULL, UserId = NULL, CreatedByUserId = NULL, UpdatedByUserId = NULL;
    DELETE dbo.Employees;
    UPDATE dbo.Departments SET HeadUserId = NULL;
    UPDATE dbo.SystemSettings SET UpdatedByUserId = NULL;
    DELETE dbo.UserFacilityScopes;
    DELETE dbo.UserRoles;
    DELETE dbo.Users;
    DELETE dbo.Readers;
    UPDATE dbo.Locations SET ParentLocationId = NULL;
    DELETE dbo.Locations;
    DELETE dbo.Departments;

    IF @WasAuditTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_AuditLogs_AppendOnly ON dbo.AuditLogs;
    IF @WasAccessTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_AccessLogs_AppendOnly ON dbo.AccessLogs;
    IF @WasEmployeeHistoryTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_EmployeeHistory_AppendOnly ON dbo.EmployeeHistory;

    -- Restart identity counters at 1
    DBCC CHECKIDENT (N'dbo.Users', RESEED, 0)        WITH NO_INFOMSGS;
    DBCC CHECKIDENT (N'dbo.Employees', RESEED, 0)    WITH NO_INFOMSGS;
    DBCC CHECKIDENT (N'dbo.Departments', RESEED, 0)  WITH NO_INFOMSGS;
    DBCC CHECKIDENT (N'dbo.Locations', RESEED, 0)    WITH NO_INFOMSGS;
    DBCC CHECKIDENT (N'dbo.RFIDCards', RESEED, 0)    WITH NO_INFOMSGS;
    DBCC CHECKIDENT (N'dbo.CardRequests', RESEED, 0) WITH NO_INFOMSGS;

    COMMIT;
    PRINT N'All business data wiped. Roles, permissions, menus and settings kept.';
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK;
        THROW;
    END CATCH
END
GO


/*=====================================================================
  SECTION 2 (optional) - DEPARTMENT AND LOCATION
  Employees may have NULL department/location, so this is optional.
  LocationType: Campus | Building | Floor | Wing | Zone
=====================================================================*/
SET NOCOUNT ON;

DECLARE @DepartmentCode NVARCHAR(20)  = N'IT';
DECLARE @DepartmentName NVARCHAR(150) = N'Information Technology';
DECLARE @LocationCode   NVARCHAR(30)  = N'HQ';
DECLARE @LocationName   NVARCHAR(150) = N'Head Office';
DECLARE @LocationType   NVARCHAR(20)  = N'Campus'; -- Campus | Building | Floor | Wing | Zone

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = @DepartmentCode)
    INSERT dbo.Departments (DepartmentCode, DepartmentName)
    VALUES (@DepartmentCode, @DepartmentName);

IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE LocationCode = @LocationCode)
    INSERT dbo.Locations (LocationCode, LocationName, LocationType)
    VALUES (@LocationCode, @LocationName, @LocationType);

SELECT * FROM dbo.Departments;
SELECT * FROM dbo.Locations;
GO


/*=====================================================================
  SECTION 3 - CREATE USER + EMPLOYEE + ROLES
  Edit the variables, then run. Re-running is safe (nothing duplicated).

  @Roles (comma separated, "Employee" is always added):
     Employee, Manager, HRAdmin, SecurityTeam, SecurityHead,
     IdCardTeam, AccessControlTeam, SystemAdmin
  Mid-semester screens use: Employee, Manager, HRAdmin, SecurityTeam,
  SecurityHead, IdCardTeam.
=====================================================================*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Email          NVARCHAR(256) = N'your.name@yourtenant.onmicrosoft.com'; -- must match the Microsoft sign-in email/UPN
DECLARE @FirstName      NVARCHAR(100) = N'Sri';
DECLARE @LastName       NVARCHAR(100) = N'Krishna';
DECLARE @EmployeeNumber NVARCHAR(30)  = N'EMP0001';
DECLARE @Designation    NVARCHAR(100) = N'IT Manager';
DECLARE @EmployeeType   NVARCHAR(20)  = N'Permanent';        -- Permanent | Contract | Intern | Vendor
DECLARE @JoinDate       DATE          = CAST(SYSUTCDATETIME() AS DATE);
DECLARE @DeptCode       NVARCHAR(20)  = N'IT';               -- NULL for none
DECLARE @LocationCode   NVARCHAR(30)  = N'HQ';               -- NULL for none
DECLARE @ManagerEmpNo   NVARCHAR(30)  = NULL;                -- e.g. N'EMP0001' to report to that employee
DECLARE @Roles          NVARCHAR(400) = N'Employee,HRAdmin,IdCardTeam';

BEGIN TRAN;

DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE Email = @Email);
IF @UserId IS NULL
BEGIN
    INSERT dbo.Users (DisplayName, Email, IsActive, AllFacilities)
    VALUES (LEFT(CONCAT(@FirstName, N' ', @LastName), 150), @Email, 1, 1);
    SET @UserId = SCOPE_IDENTITY();
END

IF NOT EXISTS (SELECT 1 FROM dbo.Employees WHERE UserId = @UserId)
BEGIN
    INSERT dbo.Employees (EmployeeNumber, FirstName, LastName, WorkEmail, Designation, EmployeeType, DepartmentId, ManagerEmployeeId,
                          LocationId, EmploymentStatus, JoinDate, UserId, CreatedByUserId)
    VALUES (@EmployeeNumber, @FirstName, @LastName, @Email, NULLIF(LTRIM(RTRIM(@Designation)), N''),
            @EmployeeType,
            (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = @DeptCode),
            (SELECT EmployeeId FROM dbo.Employees WHERE EmployeeNumber = @ManagerEmpNo),
            (SELECT LocationId FROM dbo.Locations WHERE LocationCode = @LocationCode),
            N'Active', @JoinDate, @UserId, @UserId);
END

INSERT dbo.UserRoles (UserId, RoleId)
SELECT DISTINCT @UserId, r.RoleId
FROM dbo.Roles r
WHERE (r.RoleName IN (SELECT LTRIM(RTRIM(value)) FROM STRING_SPLIT(@Roles, N',')) OR r.RoleName = N'Employee')
  AND NOT EXISTS (SELECT 1 FROM dbo.UserRoles x WHERE x.UserId = @UserId AND x.RoleId = r.RoleId);

COMMIT;

SELECT u.UserId, u.Email, u.IsActive, e.EmployeeNumber, e.EmploymentStatus,
       (SELECT STRING_AGG(r.RoleName, N', ') FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId = ur.RoleId WHERE ur.UserId = u.UserId) AS Roles
FROM dbo.Users u LEFT JOIN dbo.Employees e ON e.UserId = u.UserId
WHERE u.UserId = @UserId;
GO


/*=====================================================================
  SECTION 4 - ADD / REMOVE A ROLE FOR AN EXISTING USER
=====================================================================*/
SET NOCOUNT ON;

DECLARE @Email    NVARCHAR(256) = N'your.name@yourtenant.onmicrosoft.com';
DECLARE @RoleName NVARCHAR(50)  = N'SecurityTeam';
DECLARE @Action   NVARCHAR(10)  = N'ADD';            -- ADD | REMOVE

DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE Email = @Email);
DECLARE @RoleId INT = (SELECT RoleId FROM dbo.Roles WHERE RoleName = @RoleName);
IF @UserId IS NULL OR @RoleId IS NULL THROW 50404, N'User or role not found.', 1;

IF @Action = N'ADD' AND NOT EXISTS (SELECT 1 FROM dbo.UserRoles WHERE UserId = @UserId AND RoleId = @RoleId)
    INSERT dbo.UserRoles (UserId, RoleId) VALUES (@UserId, @RoleId);
ELSE IF @Action = N'REMOVE'
    DELETE dbo.UserRoles WHERE UserId = @UserId AND RoleId = @RoleId AND @RoleName <> N'Employee';

SELECT r.RoleName FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId = ur.RoleId WHERE ur.UserId = @UserId ORDER BY r.RoleName;
GO


/*=====================================================================
  SECTION 5 - ASSIGN DESIGNATION, DEPARTMENT, LOCATION AND MANAGER
  Use NULL to clear any of these assignments. If the manager is linked
  to a user, this query grants that user the Manager role immediately.
=====================================================================*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @EmployeeNumber NVARCHAR(30) = N'EMP0002';
DECLARE @Designation    NVARCHAR(100) = N'Business Analyst'; -- NULL to clear
DECLARE @DepartmentCode NVARCHAR(20) = N'IT';        -- NULL to clear
DECLARE @LocationCode   NVARCHAR(30) = N'HQ';        -- NULL to clear
DECLARE @ManagerEmpNo   NVARCHAR(30) = N'EMP0001';   -- NULL to clear

DECLARE @EmployeeId INT = (SELECT EmployeeId FROM dbo.Employees WHERE EmployeeNumber = @EmployeeNumber);
DECLARE @DeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = @DepartmentCode);
DECLARE @LocationId INT = (SELECT LocationId FROM dbo.Locations WHERE LocationCode = @LocationCode);
DECLARE @MgrId INT = (SELECT EmployeeId FROM dbo.Employees WHERE EmployeeNumber = @ManagerEmpNo);

IF @EmployeeId IS NULL THROW 50404, N'Employee not found.', 1;
IF @DepartmentCode IS NOT NULL AND @DeptId IS NULL THROW 50404, N'Department not found. Run Section 2 first.', 1;
IF @LocationCode IS NOT NULL AND @LocationId IS NULL THROW 50404, N'Location not found. Run Section 2 first.', 1;
IF @ManagerEmpNo IS NOT NULL AND @MgrId IS NULL THROW 50404, N'Manager employee not found.', 1;
IF @EmployeeId = @MgrId THROW 50400, N'An employee cannot be their own manager.', 1;

BEGIN TRAN;

UPDATE dbo.Employees
SET Designation = NULLIF(LTRIM(RTRIM(@Designation)), N''),
    DepartmentId = @DeptId,
    LocationId = @LocationId,
    ManagerEmployeeId = @MgrId,
    UpdatedAtUtc = SYSUTCDATETIME()
WHERE EmployeeId = @EmployeeId;

INSERT dbo.UserRoles (UserId, RoleId)
SELECT m.UserId, r.RoleId
FROM dbo.Employees m
JOIN dbo.Roles r ON r.RoleName = N'Manager'
WHERE m.EmployeeId = @MgrId
  AND m.UserId IS NOT NULL
  AND NOT EXISTS
      (SELECT 1 FROM dbo.UserRoles ur WHERE ur.UserId = m.UserId AND ur.RoleId = r.RoleId);

COMMIT;

SELECT e.EmployeeNumber, e.FirstName, e.LastName, e.Designation,
       d.DepartmentCode, d.DepartmentName,
       l.LocationCode, l.LocationName,
       m.EmployeeNumber AS ManagerEmployeeNumber,
       CONCAT(m.FirstName, N' ', m.LastName) AS ManagerName
FROM dbo.Employees e
LEFT JOIN dbo.Departments d ON d.DepartmentId = e.DepartmentId
LEFT JOIN dbo.Locations l ON l.LocationId = e.LocationId
LEFT JOIN dbo.Employees m ON m.EmployeeId = e.ManagerEmployeeId
WHERE e.EmployeeId = @EmployeeId;
GO


/*=====================================================================
  SECTION 6 - DEACTIVATE / REACTIVATE / HARD-DELETE ONE EMPLOYEE
  @Mode: DEACTIVATE | REACTIVATE | DELETE
  DELETE removes the employee, their user, roles and their own card /
  request rows. History tables are append-only, so DELETE temporarily
  disables those triggers inside the transaction.
=====================================================================*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Email NVARCHAR(256) = N'someone@yourtenant.onmicrosoft.com';
DECLARE @Mode  NVARCHAR(12)  = N'DEACTIVATE';

DECLARE @UserId INT = (SELECT UserId FROM dbo.Users WHERE Email = @Email);
DECLARE @EmpId  INT = (SELECT EmployeeId FROM dbo.Employees WHERE WorkEmail = @Email);
IF @UserId IS NULL AND @EmpId IS NULL THROW 50404, N'No user/employee with that email.', 1;

BEGIN TRAN;
IF @Mode = N'DEACTIVATE'
BEGIN
    UPDATE dbo.Users SET IsActive = 0, UpdatedAtUtc = SYSUTCDATETIME() WHERE UserId = @UserId;
    UPDATE dbo.Employees SET EmploymentStatus = N'Inactive', UpdatedAtUtc = SYSUTCDATETIME() WHERE EmployeeId = @EmpId;
END
ELSE IF @Mode = N'REACTIVATE'
BEGIN
    UPDATE dbo.Users SET IsActive = 1, UpdatedAtUtc = SYSUTCDATETIME() WHERE UserId = @UserId;
    UPDATE dbo.Employees SET EmploymentStatus = N'Active', UpdatedAtUtc = SYSUTCDATETIME() WHERE EmployeeId = @EmpId;
END
ELSE IF @Mode = N'DELETE'
BEGIN
    DECLARE @WasAuditTriggerEnabled BIT = 0;
    DECLARE @WasAccessTriggerEnabled BIT = 0;
    DECLARE @WasEmployeeHistoryTriggerEnabled BIT = 0;

    SELECT @WasAuditTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_AuditLogs_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.AuditLogs');
    SELECT @WasAccessTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_AccessLogs_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.AccessLogs');
    SELECT @WasEmployeeHistoryTriggerEnabled = CASE WHEN is_disabled = 0 THEN 1 ELSE 0 END
    FROM sys.triggers
    WHERE name = N'trg_EmployeeHistory_AppendOnly' AND parent_id = OBJECT_ID(N'dbo.EmployeeHistory');

    IF @WasAuditTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_AuditLogs_AppendOnly ON dbo.AuditLogs;
    IF @WasAccessTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_AccessLogs_AppendOnly ON dbo.AccessLogs;
    IF @WasEmployeeHistoryTriggerEnabled = 1
        DISABLE TRIGGER dbo.trg_EmployeeHistory_AppendOnly ON dbo.EmployeeHistory;

    DELETE h FROM dbo.CardRequestHistory h
      WHERE h.ActorUserId = @UserId
         OR h.CardRequestId IN (SELECT CardRequestId FROM dbo.CardRequests WHERE EmployeeId = @EmpId OR RequestedByUserId = @UserId);
    UPDATE dbo.RFIDCards SET ReplacedByCardId = NULL, CardRequestId = NULL WHERE EmployeeId = @EmpId;
    UPDATE dbo.CardRequests SET OldCardId = NULL, NewCardId = NULL WHERE EmployeeId = @EmpId OR RequestedByUserId = @UserId;
    DELETE dbo.CardRequests WHERE EmployeeId = @EmpId OR RequestedByUserId = @UserId;
    DELETE dbo.RFIDCards WHERE EmployeeId = @EmpId;

    DELETE dbo.Notifications WHERE UserId = @UserId;
    DELETE dbo.AuditLogs WHERE ActorUserId = @UserId;
    DELETE dbo.EmployeePhotos WHERE EmployeeId = @EmpId;
    DELETE dbo.EmployeeHistory WHERE EmployeeId = @EmpId OR ChangedByUserId = @UserId;

    UPDATE dbo.Employees SET ManagerEmployeeId = NULL WHERE ManagerEmployeeId = @EmpId;
    UPDATE dbo.Employees SET CreatedByUserId = NULL WHERE CreatedByUserId = @UserId;
    UPDATE dbo.Employees SET UpdatedByUserId = NULL WHERE UpdatedByUserId = @UserId;
    UPDATE dbo.Departments SET HeadUserId = NULL WHERE HeadUserId = @UserId;
    UPDATE dbo.SystemSettings SET UpdatedByUserId = NULL WHERE UpdatedByUserId = @UserId;
    DELETE dbo.UserFacilityScopes WHERE UserId = @UserId;
    DELETE dbo.UserRoles WHERE UserId = @UserId;
    DELETE dbo.Employees WHERE EmployeeId = @EmpId;
    DELETE dbo.Users WHERE UserId = @UserId;

    IF @WasAuditTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_AuditLogs_AppendOnly ON dbo.AuditLogs;
    IF @WasAccessTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_AccessLogs_AppendOnly ON dbo.AccessLogs;
    IF @WasEmployeeHistoryTriggerEnabled = 1
        ENABLE TRIGGER dbo.trg_EmployeeHistory_AppendOnly ON dbo.EmployeeHistory;
END
ELSE THROW 50400, N'@Mode must be DEACTIVATE, REACTIVATE or DELETE.', 1;
COMMIT;
GO


/*=====================================================================
  SECTION 7 - CHECK QUERIES
=====================================================================*/
SELECT u.UserId, u.DisplayName, u.Email, u.IsActive, u.EntraObjectId,
       e.EmployeeNumber, e.EmploymentStatus, mgr.EmployeeNumber AS ManagerEmpNo,
       (SELECT STRING_AGG(r.RoleName, N', ') FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId = ur.RoleId WHERE ur.UserId = u.UserId) AS Roles
FROM dbo.Users u
LEFT JOIN dbo.Employees e   ON e.UserId = u.UserId
LEFT JOIN dbo.Employees mgr ON mgr.EmployeeId = e.ManagerEmployeeId
ORDER BY u.UserId;

SELECT RoleId, RoleName, Description FROM dbo.Roles ORDER BY RoleId;

SELECT t.name AS TableName, SUM(p.rows) AS Rows
FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
GROUP BY t.name ORDER BY t.name;
GO
