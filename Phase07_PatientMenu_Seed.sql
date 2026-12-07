-- Phase 07 (proposed, not executed): add a separate "My Profile" menu for Patient role
-- Run only against approved test DB first (MediConnect_Test_DB), then MediConnect_DB only with explicit approval.
-- Idempotent: uses MenuCode PATIENT_PROFILE.

SET NOCOUNT ON;

DECLARE @MenuId INT;
SELECT @MenuId = MenuId FROM dbo.Menus WHERE MenuCode = 'PATIENT_PROFILE';

IF @MenuId IS NULL
BEGIN
    INSERT INTO dbo.Menus (ParentMenuId, MenuName, MenuCode, MenuUrl, Icon, SortOrder, IsVisible, IsActive)
    VALUES (NULL, N'My Profile', N'PATIENT_PROFILE', N'/Patient/MyProfile', N'bi bi-person', 10, 1, 1);
    SET @MenuId = SCOPE_IDENTITY();
    PRINT 'Inserted PATIENT_PROFILE menu.';
END
ELSE
BEGIN
    PRINT 'PATIENT_PROFILE menu already exists.';
END

-- Grant Patient role (NormalizedRoleName='PATIENT') CanView only
DECLARE @PatientRoleId INT;
SELECT @PatientRoleId = RoleId FROM dbo.Roles WHERE NormalizedRoleName = 'PATIENT' AND IsActive = 1;

IF @PatientRoleId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.RoleMenuPermissions WHERE RoleId = @PatientRoleId AND MenuId = @MenuId)
    BEGIN
        INSERT INTO dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
        VALUES (@PatientRoleId, @MenuId, 1, 0, 0, 0, 0);
        PRINT 'Granted Patient role CanView on PATIENT_PROFILE.';
    END
    ELSE
    BEGIN
        PRINT 'Patient role already has RoleMenuPermission for PATIENT_PROFILE.';
    END
END
ELSE
BEGIN
    PRINT 'Patient role not found or inactive.';
END

-- Ensure Super Admin still has PATIENTS (existing) menu; do not grant Super Admin PATIENT_PROFILE by default unless desired.
-- (No change to existing PATIENTS RoleMenuPermissions.)
