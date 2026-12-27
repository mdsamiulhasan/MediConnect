-- Phase 17: Email OTP-based password recovery support on dbo.PasswordResetTokens.
-- Idempotent: safe to run multiple times against the same database.
--
-- Preconditions:
--   * dbo.PasswordResetTokens already exists (the existing password reset table).
--   * No table is dropped, renamed, or recreated. No data is deleted.
--
-- This script is prepared only. It is NOT executed automatically by the application.
-- Review and run it deliberately against MediConnect_DB.

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
    BEGIN
        THROW 51701, 'dbo.PasswordResetTokens does not exist. Phase 17 was not applied.', 1;
    END

    /* 1. Failed OTP verification attempts for the row's current OTP (0..MaxOtpAttempts). */
    IF COL_LENGTH(N'dbo.PasswordResetTokens', N'FailedAttempts') IS NULL
    BEGIN
        ALTER TABLE dbo.PasswordResetTokens
            ADD FailedAttempts INT NOT NULL
                CONSTRAINT DF_PasswordResetTokens_FailedAttempts DEFAULT (0);
    END

    /* 2. Timestamp when the OTP on this row was successfully verified (NULL = OTP not verified).
          Once VerifiedAt is set, the same OTP row can never be verified again. */
    IF COL_LENGTH(N'dbo.PasswordResetTokens', N'VerifiedAt') IS NULL
    BEGIN
        ALTER TABLE dbo.PasswordResetTokens
            ADD VerifiedAt DATETIME2(6) NULL;
    END

    /* 3. SHA-256 Base64 hash of the short-lived password-reset authorization token issued
          only after a successful OTP verification. The raw token is never stored. */
    IF COL_LENGTH(N'dbo.PasswordResetTokens', N'ResetAuthTokenHash') IS NULL
    BEGIN
        ALTER TABLE dbo.PasswordResetTokens
            ADD ResetAuthTokenHash NVARCHAR(100) NULL;
    END

    /* 4. Expiry of the password-reset authorization token (independent of the OTP expiry). */
    IF COL_LENGTH(N'dbo.PasswordResetTokens', N'ResetAuthTokenExpiresAt') IS NULL
    BEGIN
        ALTER TABLE dbo.PasswordResetTokens
            ADD ResetAuthTokenExpiresAt DATETIME2(6) NULL;
    END

    /* 5. Non-negative attempt guard. */
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.check_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.PasswordResetTokens')
          AND name = N'CK_PasswordResetTokens_FailedAttempts'
    )
    BEGIN
        /* Dynamic SQL defers name resolution until after FailedAttempts exists in the same batch. */
        EXEC(N'ALTER TABLE dbo.PasswordResetTokens WITH CHECK
            ADD CONSTRAINT CK_PasswordResetTokens_FailedAttempts CHECK (FailedAttempts >= 0);');
    END

    /* 6. Unique lookup for password-reset authorization tokens (NULLs excluded). */
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.PasswordResetTokens')
          AND name = N'UX_PasswordResetTokens_ResetAuthTokenHash'
    )
    BEGIN
        /* Dynamic SQL defers name resolution until after ResetAuthTokenHash exists. */
        EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX UX_PasswordResetTokens_ResetAuthTokenHash
            ON dbo.PasswordResetTokens (ResetAuthTokenHash)
            WHERE ResetAuthTokenHash IS NOT NULL;');
    END

    /* 7. Supports per-account cooldown and hourly request-limit queries. */
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.PasswordResetTokens')
          AND name = N'IX_PasswordResetTokens_UserId_CreatedAt'
    )
    BEGIN
        CREATE NONCLUSTERED INDEX IX_PasswordResetTokens_UserId_CreatedAt
            ON dbo.PasswordResetTokens (UserId, CreatedAt);
    END

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
