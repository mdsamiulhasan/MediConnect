/* Phase 12 privacy migration proposal. Review and approve before execution.
   Existing profiles start private. This file has not been executed. */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.DoctorProfiles', N'U') IS NULL
        THROW 51009, 'dbo.DoctorProfiles is missing; no Phase 12 migration was applied.', 1;

    IF COL_LENGTH(N'dbo.DoctorProfiles', N'IsPublic') IS NULL
    BEGIN
        ALTER TABLE dbo.DoctorProfiles
            ADD IsPublic BIT NOT NULL
                CONSTRAINT DF_DoctorProfiles_IsPublic DEFAULT (0) WITH VALUES;
    END;

    IF EXISTS
    (
        SELECT 1 FROM sys.columns
        WHERE object_id=OBJECT_ID(N'dbo.DoctorProfiles') AND name=N'IsPublic'
          AND (system_type_id<>104 OR is_nullable=1)
    )
        THROW 51010, 'DoctorProfiles.IsPublic exists with an incompatible type or nullability.', 1;

    IF EXISTS
    (
        SELECT 1 FROM sys.indexes i
        WHERE i.object_id=OBJECT_ID(N'dbo.DoctorProfiles') AND i.name=N'IX_DoctorProfiles_PublicDirectory'
          AND (i.is_unique=1
            OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=1 AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.DoctorProfiles'),N'IsPublic',N'ColumnId'))
            OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=2 AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.DoctorProfiles'),N'IsActive',N'ColumnId'))
            OR NOT EXISTS(SELECT 1 FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal=3 AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.DoctorProfiles'),N'FullName',N'ColumnId')))
    )
        THROW 51011, 'The existing public Doctor directory index has an incompatible definition.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id=OBJECT_ID(N'dbo.DoctorProfiles') AND name=N'IX_DoctorProfiles_PublicDirectory'
    )
        CREATE INDEX IX_DoctorProfiles_PublicDirectory
            ON dbo.DoctorProfiles(IsPublic, IsActive, FullName)
            INCLUDE (Slug, Designation, PrimarySpecialty, ProfileImagePath);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    ;THROW;
END CATCH;
