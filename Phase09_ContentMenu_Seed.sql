-- Phase 09 (PREPARED ONLY - DO NOT EXECUTE without approval)
-- Target database: MediConnect_DB (actual configured DB)
-- Purpose: Point the existing CONTENT menu at the DoctorContent MVC controller
--          and grant the Doctor role management access to that menu.
-- Idempotent: safe to re-run. Existing Super Admin permissions are preserved.
-- This script does NOT execute automatically; review and approve before running.

SET NOCOUNT ON;

DECLARE @MenuId INT;
SELECT @MenuId = MenuId FROM dbo.Menus WHERE MenuCode = N'CONTENT';

IF @MenuId IS NULL
BEGIN
    INSERT INTO dbo.Menus (ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive)
    VALUES (NULL, N'Content Management', N'CONTENT', N'/DoctorContent/Index', N'bi bi-collection-play', 4, 1, 1);
    SET @MenuId = SCOPE_IDENTITY();
    PRINT 'Inserted CONTENT menu.';
END
ELSE
BEGIN
    -- Repoint existing menu to the Phase 09 MVC controller if needed.
    IF NOT EXISTS (SELECT 1 FROM dbo.Menus WHERE MenuId = @MenuId AND MenuUrl = N'/DoctorContent/Index')
    BEGIN
        UPDATE dbo.Menus
        SET MenuUrl = N'/DoctorContent/Index', IsVisible = 1, IsActive = 1
        WHERE MenuId = @MenuId;
        PRINT 'Updated CONTENT menu URL to /DoctorContent/Index.';
    END
    ELSE
    BEGIN
        PRINT 'CONTENT menu already points to /DoctorContent/Index.';
    END
END

-- Ensure Super Admin retains full access (idempotent insert-if-missing; never downgrades an existing row).
DECLARE @SuperAdminRoleId INT;
SELECT @SuperAdminRoleId = RoleId FROM dbo.Roles WHERE NormalizedRoleName = N'SUPERADMIN';

IF @SuperAdminRoleId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @SuperAdminRoleId AND MenuId = @MenuId)
BEGIN
    INSERT INTO dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
    VALUES (@SuperAdminRoleId, @MenuId, 1, 1, 1, 1, 1);
    PRINT 'Granted Super Admin full access to CONTENT menu.';
END

-- Grant Doctor role menu access (View/Add/Edit/Delete; API still enforces per-doctor ownership).
DECLARE @DoctorRoleId INT;
SELECT @DoctorRoleId = RoleId FROM dbo.Roles WHERE NormalizedRoleName = N'DOCTOR' AND IsActive = 1;

IF @DoctorRoleId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @DoctorRoleId AND MenuId = @MenuId)
    BEGIN
        INSERT INTO dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
        VALUES (@DoctorRoleId, @MenuId, 1, 1, 1, 1, 0);
        PRINT 'Granted Doctor role View/Add/Edit/Delete on CONTENT menu.';
    END
    ELSE
    BEGIN
        UPDATE dbo.RoleMenuPermissions
        SET CanDelete = 1
        WHERE RoleId = @DoctorRoleId AND MenuId = @MenuId AND CanView = 1;
        PRINT 'Doctor role already has a RoleMenuPermission for CONTENT menu.';
    END
END
ELSE
BEGIN
    PRINT 'Doctor role not found or inactive; skipped.';
END
