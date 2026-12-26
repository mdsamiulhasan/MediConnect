-- Phase 15: add the "Appointment Requests" admin menu and grant Super Admin access.
-- Idempotent: safe to run multiple times against the same database.

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @MenuCode NVARCHAR(100) = N'APPOINTMENT_REQUESTS';
DECLARE @MenuId INT;
SELECT @MenuId = MenuId FROM dbo.Menus WHERE MenuCode = @MenuCode;

IF @MenuId IS NULL
BEGIN
    BEGIN TRAN;

    -- Make room for the new item right after "Appointments" in the root menu order.
    UPDATE dbo.Menus
    SET SortOrder = SortOrder + 1
    WHERE ParentMenuId IS NULL
      AND SortOrder >= 7
      AND MenuCode <> @MenuCode;

    INSERT INTO dbo.Menus (ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive)
    VALUES (NULL, N'Appointment Requests', @MenuCode, N'/AppointmentRequest/Index', N'bi bi-inbox', 7, 1, 1);

    SET @MenuId = SCOPE_IDENTITY();

    COMMIT;
    PRINT 'Inserted APPOINTMENT_REQUESTS menu.';
END
ELSE
BEGIN
    UPDATE dbo.Menus
    SET MenuName = N'Appointment Requests',
        MenuUrl = N'/AppointmentRequest/Index',
        Icon = N'bi bi-inbox',
        IsVisible = 1,
        IsActive = 1
    WHERE MenuId = @MenuId;

    PRINT 'APPOINTMENT_REQUESTS menu already exists; refreshed.';
END

-- Grant the menu to Super Admin (appointment requests are admin-only).
DECLARE @SuperAdminRoleId INT;
SELECT @SuperAdminRoleId = RoleId
FROM dbo.Roles
WHERE NormalizedRoleName = N'SUPERADMIN';

IF @SuperAdminRoleId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @SuperAdminRoleId AND MenuId = @MenuId)
    BEGIN
        INSERT INTO dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
        VALUES (@SuperAdminRoleId, @MenuId, 1, 1, 1, 1, 1);
        PRINT 'Granted Super Admin access to APPOINTMENT_REQUESTS.';
    END
    ELSE
    BEGIN
        UPDATE dbo.RoleMenuPermissions
        SET CanView = 1, CanAdd = 1, CanEdit = 1, CanDelete = 1, CanExport = 1
        WHERE RoleId = @SuperAdminRoleId AND MenuId = @MenuId;
        PRINT 'Super Admin already has APPOINTMENT_REQUESTS access; refreshed.';
    END
END
ELSE
BEGIN
    PRINT 'Super Admin role not found; menu created without assignment.';
END
