-- Phase 06: Ensure DOCTOR menu is visible to Doctor role (idempotent)
-- Run only against approved database (MediConnect_Test_DB first, then MediConnect_DB with approval).
-- Does not modify existing Super Admin assignments.

SET NOCOUNT ON;

DECLARE @MenuId INT;
SELECT @MenuId = MenuId FROM dbo.Menus WHERE MenuCode = 'DOCTOR';

IF @MenuId IS NULL
BEGIN
    PRINT 'DOCTOR menu not found. Aborting.';
    RETURN;
END

-- Grant DOCTOR role (NormalizedRoleName='DOCTOR') CanView on DOCTOR menu
DECLARE @DoctorRoleId INT;
SELECT @DoctorRoleId = RoleId FROM dbo.Roles WHERE NormalizedRoleName = 'DOCTOR' AND IsActive = 1;

IF @DoctorRoleId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @DoctorRoleId AND MenuId = @MenuId)
    BEGIN
        INSERT INTO dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
        VALUES (@DoctorRoleId, @MenuId, 1, 0, 1, 0, 0);
        PRINT 'Inserted RoleMenuPermissions for Doctor role on DOCTOR menu.';
    END
    ELSE
    BEGIN
        PRINT 'RoleMenuPermissions for Doctor role on DOCTOR menu already exists.';
    END
END
ELSE
BEGIN
    PRINT 'Doctor role not found or inactive.';
END
