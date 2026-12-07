/*
  MediConnect_Test_DB - Phase 03 Authentication Schema
  Database: MediConnect_Test_DB
  Status: CORRECTED PROPOSAL - NOT EXECUTED
*/

USE MediConnect_Test_DB;
GO

SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* =========================================================
   1. OPTIONAL ACCOUNT LOCKOUT SUPPORT ON AppUsers
   ========================================================= */
BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.AppUsers', N'AccessFailedCount') IS NULL
    BEGIN
        ALTER TABLE dbo.AppUsers
            ADD AccessFailedCount INT NOT NULL
                CONSTRAINT DF_AppUsers_AccessFailedCount DEFAULT 0;
    END

    IF COL_LENGTH(N'dbo.AppUsers', N'LockoutEnd') IS NULL
    BEGIN
        ALTER TABLE dbo.AppUsers
            ADD LockoutEnd DATETIME2(0) NULL;
    END

    IF COL_LENGTH(N'dbo.AppUsers', N'LockoutEnabled') IS NULL
    BEGIN
        ALTER TABLE dbo.AppUsers
            ADD LockoutEnabled BIT NOT NULL
                CONSTRAINT DF_AppUsers_LockoutEnabled DEFAULT 1;
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* =========================================================
   2. PASSWORD RESET TOKEN HASH UNIQUENESS
   ========================================================= */
BEGIN TRY
    BEGIN TRANSACTION;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_PasswordResetTokens_TokenHash'
          AND object_id = OBJECT_ID(N'dbo.PasswordResetTokens')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_PasswordResetTokens_TokenHash
            ON dbo.PasswordResetTokens(TokenHash);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* =========================================================
   3. REFRESH TOKENS TABLE
   ========================================================= */
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.RefreshTokens
        (
            RefreshTokenId      BIGINT IDENTITY(1,1) NOT NULL
                CONSTRAINT PK_RefreshTokens PRIMARY KEY,
            UserId              INT NOT NULL,
            TokenHash           NVARCHAR(500) NOT NULL,
            ExpiresAt           DATETIME2(0) NOT NULL,
            CreatedAt           DATETIME2(0) NOT NULL
                CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT SYSDATETIME(),
            RevokedAt           DATETIME2(0) NULL,
            ReplacedByTokenHash NVARCHAR(500) NULL,
            CreatedByIp         NVARCHAR(45) NULL,
            RevokedByIp         NVARCHAR(45) NULL,
            CONSTRAINT FK_RefreshTokens_AppUsers
                FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId)
        );
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_RefreshTokens_TokenHash'
          AND object_id = OBJECT_ID(N'dbo.RefreshTokens')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_RefreshTokens_TokenHash
            ON dbo.RefreshTokens(TokenHash);
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_RefreshTokens_UserId_ExpiresAt'
          AND object_id = OBJECT_ID(N'dbo.RefreshTokens')
    )
    BEGIN
        CREATE INDEX IX_RefreshTokens_UserId_ExpiresAt
            ON dbo.RefreshTokens(UserId, ExpiresAt);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

PRINT 'Phase 03 authentication schema proposal definitions listed (not executed).';
GO

