/*
    Phase 18: Individual user menu grants.
    Additive only: does not alter dbo.RoleMenuPermissions or existing grants.
    Review and execute separately after application deployment approval.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.UserMenuPermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserMenuPermissions
    (
        UserMenuPermissionId INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_UserMenuPermissions PRIMARY KEY,
        UserId INT NOT NULL,
        MenuId INT NOT NULL,
        CanView BIT NOT NULL CONSTRAINT DF_UserMenuPermissions_CanView DEFAULT (0),
        CanAdd BIT NOT NULL CONSTRAINT DF_UserMenuPermissions_CanAdd DEFAULT (0),
        CanEdit BIT NOT NULL CONSTRAINT DF_UserMenuPermissions_CanEdit DEFAULT (0),
        CanDelete BIT NOT NULL CONSTRAINT DF_UserMenuPermissions_CanDelete DEFAULT (0),
        CanExport BIT NOT NULL CONSTRAINT DF_UserMenuPermissions_CanExport DEFAULT (0),
        CONSTRAINT FK_UserMenuPermissions_AppUsers FOREIGN KEY (UserId)
            REFERENCES dbo.AppUsers(UserId) ON DELETE CASCADE,
        CONSTRAINT FK_UserMenuPermissions_Menus FOREIGN KEY (MenuId)
            REFERENCES dbo.Menus(MenuId) ON DELETE CASCADE,
        CONSTRAINT UQ_UserMenuPermissions_User_Menu UNIQUE (UserId, MenuId),
        CONSTRAINT CK_UserMenuPermissions_ViewRequired CHECK
            (CanView = 1 OR (CanAdd = 0 AND CanEdit = 0 AND CanDelete = 0 AND CanExport = 0))
    );

    CREATE INDEX IX_UserMenuPermissions_UserId
        ON dbo.UserMenuPermissions(UserId) INCLUDE (MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport);
END;

COMMIT TRANSACTION;
