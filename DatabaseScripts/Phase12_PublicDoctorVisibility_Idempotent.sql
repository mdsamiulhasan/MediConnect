/* Phase 12 privacy migration proposal. Review and approve before execution.
   Existing profiles start private. This file has not been executed. */
IF COL_LENGTH(N'dbo.DoctorProfiles', N'IsPublic') IS NULL
BEGIN
    ALTER TABLE dbo.DoctorProfiles
        ADD IsPublic BIT NOT NULL
            CONSTRAINT DF_DoctorProfiles_IsPublic DEFAULT (0) WITH VALUES;
END;
GO

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.DoctorProfiles')
      AND name = N'IX_DoctorProfiles_PublicDirectory'
)
BEGIN
    CREATE INDEX IX_DoctorProfiles_PublicDirectory
        ON dbo.DoctorProfiles(IsPublic, IsActive, FullName)
        INCLUDE (Slug, Designation, PrimarySpecialty, ProfileImagePath);
END;
GO
