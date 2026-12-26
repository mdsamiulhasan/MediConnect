/*
    MediConnect_DB - SQL Server Database Setup
    Target: SQL Server 2019+
    Purpose: Doctor profile, authentication/authorization, CMS, appointments,
             patients, prescriptions, website settings and audit logging.

    IMPORTANT:
    1. Run this script in SQL Server Management Studio (SSMS).
    2. The application must create the first Super Admin using its secure
       password-hashing service. No default/plain-text admin password is seeded.
    3. Store uploaded files outside wwwroot (or in private object storage).
       Store only metadata and private storage keys/paths in ContentFiles.
    4. Review retention, privacy, consent and access policies before production.
*/

USE master;
GO

IF DB_ID(N'MediConnect_DB') IS NULL
BEGIN
    CREATE DATABASE MediConnect_DB;
END
GO

USE MediConnect_DB;
GO

/* =========================================================
   01. AUTHENTICATION
   ========================================================= */

IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUsers
    (
        UserId              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppUsers PRIMARY KEY,
        FullName            NVARCHAR(150) NOT NULL,
        UserName            NVARCHAR(100) NOT NULL,
        NormalizedUserName  NVARCHAR(100) NOT NULL,
        Email               NVARCHAR(256) NOT NULL,
        NormalizedEmail     NVARCHAR(256) NOT NULL,
        Phone               NVARCHAR(25) NULL,
        PasswordHash        NVARCHAR(1000) NOT NULL,
        SecurityStamp       UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_AppUsers_SecurityStamp DEFAULT NEWID(),
        IsEmailConfirmed    BIT NOT NULL CONSTRAINT DF_AppUsers_EmailConfirmed DEFAULT 0,
        IsActive            BIT NOT NULL CONSTRAINT DF_AppUsers_IsActive DEFAULT 1,
        IsDeleted           BIT NOT NULL CONSTRAINT DF_AppUsers_IsDeleted DEFAULT 0,
        LastLoginAt         DATETIME2(0) NULL,
        CreatedAt           DATETIME2(0) NOT NULL CONSTRAINT DF_AppUsers_CreatedAt DEFAULT SYSDATETIME(),
        CreatedBy           INT NULL,
        ModifiedAt          DATETIME2(0) NULL,
        ModifiedBy          INT NULL,
        CONSTRAINT UQ_AppUsers_UserName UNIQUE (NormalizedUserName),
        CONSTRAINT UQ_AppUsers_Email UNIQUE (NormalizedEmail)
    );
END
GO

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles
    (
        RoleId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        RoleName     NVARCHAR(100) NOT NULL,
        NormalizedRoleName NVARCHAR(100) NOT NULL,
        Description  NVARCHAR(300) NULL,
        IsSystemRole BIT NOT NULL CONSTRAINT DF_Roles_IsSystemRole DEFAULT 0,
        IsActive     BIT NOT NULL CONSTRAINT DF_Roles_IsActive DEFAULT 1,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_Roles_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_Roles_NormalizedRoleName UNIQUE (NormalizedRoleName)
    );
END
GO

IF OBJECT_ID(N'dbo.UserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserRoles
    (
        UserRoleId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserRoles PRIMARY KEY,
        UserId     INT NOT NULL,
        RoleId     INT NOT NULL,
        AssignedAt DATETIME2(0) NOT NULL CONSTRAINT DF_UserRoles_AssignedAt DEFAULT SYSDATETIME(),
        AssignedBy INT NULL,
        CONSTRAINT FK_UserRoles_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT FK_UserRoles_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId),
        CONSTRAINT UQ_UserRoles UNIQUE (UserId, RoleId)
    );
END
GO

IF OBJECT_ID(N'dbo.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Permissions
    (
        PermissionId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
        PermissionName NVARCHAR(120) NOT NULL,
        PermissionCode NVARCHAR(150) NOT NULL,
        ModuleName     NVARCHAR(100) NOT NULL,
        Description    NVARCHAR(300) NULL,
        IsActive       BIT NOT NULL CONSTRAINT DF_Permissions_IsActive DEFAULT 1,
        CONSTRAINT UQ_Permissions_Code UNIQUE (PermissionCode)
    );
END
GO

IF OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolePermissions
    (
        RolePermissionId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RolePermissions PRIMARY KEY,
        RoleId           INT NOT NULL,
        PermissionId     INT NOT NULL,
        IsAllowed        BIT NOT NULL CONSTRAINT DF_RolePermissions_IsAllowed DEFAULT 1,
        GrantedAt        DATETIME2(0) NOT NULL CONSTRAINT DF_RolePermissions_GrantedAt DEFAULT SYSDATETIME(),
        GrantedBy        INT NULL,
        CONSTRAINT FK_RolePermissions_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId),
        CONSTRAINT FK_RolePermissions_Permissions FOREIGN KEY (PermissionId) REFERENCES dbo.Permissions(PermissionId),
        CONSTRAINT UQ_RolePermissions UNIQUE (RoleId, PermissionId)
    );
END
GO

IF OBJECT_ID(N'dbo.Menus', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Menus
    (
        MenuId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Menus PRIMARY KEY,
        ParentMenuId INT NULL,
        MenuName     NVARCHAR(120) NOT NULL,
        MenuCode     NVARCHAR(120) NOT NULL,
        MenuUrl      NVARCHAR(300) NULL,
        Icon         NVARCHAR(100) NULL,
        SortOrder    INT NOT NULL CONSTRAINT DF_Menus_SortOrder DEFAULT 0,
        IsVisible    BIT NOT NULL CONSTRAINT DF_Menus_IsVisible DEFAULT 1,
        IsActive     BIT NOT NULL CONSTRAINT DF_Menus_IsActive DEFAULT 1,
        CONSTRAINT FK_Menus_Parent FOREIGN KEY (ParentMenuId) REFERENCES dbo.Menus(MenuId),
        CONSTRAINT UQ_Menus_MenuCode UNIQUE (MenuCode)
    );
END
GO

IF OBJECT_ID(N'dbo.RoleMenuPermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RoleMenuPermissions
    (
        RoleMenuPermissionId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_RoleMenuPermissions PRIMARY KEY,
        RoleId      INT NOT NULL,
        MenuId      INT NOT NULL,
        CanView     BIT NOT NULL CONSTRAINT DF_RMP_CanView DEFAULT 0,
        CanAdd      BIT NOT NULL CONSTRAINT DF_RMP_CanAdd DEFAULT 0,
        CanEdit     BIT NOT NULL CONSTRAINT DF_RMP_CanEdit DEFAULT 0,
        CanDelete   BIT NOT NULL CONSTRAINT DF_RMP_CanDelete DEFAULT 0,
        CanExport   BIT NOT NULL CONSTRAINT DF_RMP_CanExport DEFAULT 0,
        CONSTRAINT FK_RMP_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId),
        CONSTRAINT FK_RMP_Menus FOREIGN KEY (MenuId) REFERENCES dbo.Menus(MenuId),
        CONSTRAINT UQ_RoleMenuPermissions UNIQUE (RoleId, MenuId)
    );
END
GO

IF OBJECT_ID(N'dbo.PasswordResetTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PasswordResetTokens
    (
        PasswordResetTokenId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PasswordResetTokens PRIMARY KEY,
        UserId       INT NOT NULL,
        TokenHash    NVARCHAR(500) NOT NULL,
        ExpiresAt    DATETIME2(0) NOT NULL,
        UsedAt       DATETIME2(0) NULL,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_PRT_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_PRT_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

IF OBJECT_ID(N'dbo.LoginHistories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoginHistories
    (
        LoginHistoryId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoginHistories PRIMARY KEY,
        UserId         INT NULL,
        UserName       NVARCHAR(100) NULL,
        LoginAt        DATETIME2(0) NOT NULL CONSTRAINT DF_LoginHistories_LoginAt DEFAULT SYSDATETIME(),
        LogoutAt       DATETIME2(0) NULL,
        IpAddress      NVARCHAR(45) NULL,
        UserAgent      NVARCHAR(500) NULL,
        IsSuccessful   BIT NOT NULL,
        FailureReason  NVARCHAR(250) NULL,
        CONSTRAINT FK_LoginHistories_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

/* =========================================================
   02. DOCTOR PROFILE
   ========================================================= */

IF OBJECT_ID(N'dbo.DoctorProfiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorProfiles
    (
        DoctorId          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorProfiles PRIMARY KEY,
        UserId            INT NULL,
        FullName          NVARCHAR(200) NOT NULL,
        Slug              NVARCHAR(220) NULL,
        Designation       NVARCHAR(200) NULL,
        PrimarySpecialty  NVARCHAR(200) NULL,
        Biography         NVARCHAR(MAX) NULL,
        ProfileImagePath  NVARCHAR(500) NULL,
        SignatureImagePath NVARCHAR(500) NULL,
        Email             NVARCHAR(256) NULL,
        Phone             NVARCHAR(25) NULL,
        WebsiteUrl        NVARCHAR(300) NULL,
        FacebookUrl       NVARCHAR(300) NULL,
        LinkedInUrl       NVARCHAR(300) NULL,
        IsActive          BIT NOT NULL CONSTRAINT DF_DoctorProfiles_IsActive DEFAULT 1,
        CreatedAt         DATETIME2(0) NOT NULL CONSTRAINT DF_DoctorProfiles_CreatedAt DEFAULT SYSDATETIME(),
        CreatedBy         INT NULL,
        ModifiedAt        DATETIME2(0) NULL,
        ModifiedBy        INT NULL,
        CONSTRAINT FK_DoctorProfiles_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT UQ_DoctorProfiles_UserId UNIQUE (UserId),
        CONSTRAINT UQ_DoctorProfiles_Slug UNIQUE (Slug)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorQualifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorQualifications
    (
        QualificationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorQualifications PRIMARY KEY,
        DoctorId         INT NOT NULL,
        Degree           NVARCHAR(200) NOT NULL,
        Institute        NVARCHAR(250) NULL,
        PassingYear      SMALLINT NULL,
        Description      NVARCHAR(500) NULL,
        SortOrder        INT NOT NULL CONSTRAINT DF_DQ_SortOrder DEFAULT 0,
        CONSTRAINT FK_DQ_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorExperiences', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorExperiences
    (
        ExperienceId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorExperiences PRIMARY KEY,
        DoctorId     INT NOT NULL,
        Organization NVARCHAR(250) NOT NULL,
        Designation  NVARCHAR(200) NULL,
        StartDate    DATE NULL,
        EndDate      DATE NULL,
        IsCurrent    BIT NOT NULL CONSTRAINT DF_DE_IsCurrent DEFAULT 0,
        Description  NVARCHAR(MAX) NULL,
        SortOrder    INT NOT NULL CONSTRAINT DF_DE_SortOrder DEFAULT 0,
        CONSTRAINT FK_DE_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT CK_DE_Dates CHECK (EndDate IS NULL OR StartDate IS NULL OR EndDate >= StartDate)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorSpecializations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorSpecializations
    (
        SpecializationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorSpecializations PRIMARY KEY,
        DoctorId         INT NOT NULL,
        SpecializationName NVARCHAR(200) NOT NULL,
        Description      NVARCHAR(500) NULL,
        CONSTRAINT FK_DS_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorTrainings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorTrainings
    (
        TrainingId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorTrainings PRIMARY KEY,
        DoctorId     INT NOT NULL,
        TrainingName NVARCHAR(250) NOT NULL,
        Institution  NVARCHAR(250) NULL,
        Country      NVARCHAR(100) NULL,
        StartDate    DATE NULL,
        EndDate      DATE NULL,
        Description  NVARCHAR(1000) NULL,
        CONSTRAINT FK_DT_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorAwards', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorAwards
    (
        AwardId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorAwards PRIMARY KEY,
        DoctorId    INT NOT NULL,
        AwardName   NVARCHAR(250) NOT NULL,
        AwardedBy   NVARCHAR(250) NULL,
        AwardDate   DATE NULL,
        Description NVARCHAR(1000) NULL,
        CONSTRAINT FK_DA_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorChambers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorChambers
    (
        ChamberId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorChambers PRIMARY KEY,
        DoctorId       INT NOT NULL,
        ChamberName    NVARCHAR(250) NOT NULL,
        Address        NVARCHAR(500) NOT NULL,
        ContactNumber  NVARCHAR(25) NULL,
        AppointmentFee DECIMAL(12,2) NULL,
        MapUrl         NVARCHAR(500) NULL,
        IsActive       BIT NOT NULL CONSTRAINT DF_DC_IsActive DEFAULT 1,
        CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_DC_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_DC_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT CK_DC_Fee CHECK (AppointmentFee IS NULL OR AppointmentFee >= 0)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorSchedules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorSchedules
    (
        ScheduleId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorSchedules PRIMARY KEY,
        DoctorId   INT NOT NULL,
        ChamberId  INT NOT NULL,
        DayOfWeek  TINYINT NOT NULL, -- 1=Monday ... 7=Sunday (application convention)
        StartTime  TIME(0) NOT NULL,
        EndTime    TIME(0) NOT NULL,
        MaxPatients INT NULL,
        IsActive   BIT NOT NULL CONSTRAINT DF_DSch_IsActive DEFAULT 1,
        CONSTRAINT FK_DSch_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_DSch_DoctorChambers FOREIGN KEY (ChamberId) REFERENCES dbo.DoctorChambers(ChamberId),
        CONSTRAINT CK_DSch_Day CHECK (DayOfWeek BETWEEN 1 AND 7),
        CONSTRAINT CK_DSch_Time CHECK (EndTime > StartTime),
        CONSTRAINT CK_DSch_MaxPatients CHECK (MaxPatients IS NULL OR MaxPatients > 0)
    );
END
GO

IF OBJECT_ID(N'dbo.DoctorServices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DoctorServices
    (
        ServiceId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorServices PRIMARY KEY,
        DoctorId    INT NOT NULL,
        ServiceName NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        ImagePath   NVARCHAR(500) NULL,
        SortOrder   INT NOT NULL CONSTRAINT DF_DServ_SortOrder DEFAULT 0,
        IsActive    BIT NOT NULL CONSTRAINT DF_DServ_IsActive DEFAULT 1,
        CONSTRAINT FK_DServ_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );
END
GO

/* =========================================================
   03. CONTENT MANAGEMENT / SECURE PUBLISHING
   ========================================================= */

IF OBJECT_ID(N'dbo.ContentCategories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentCategories
    (
        CategoryId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentCategories PRIMARY KEY,
        CategoryName NVARCHAR(150) NOT NULL,
        Description  NVARCHAR(500) NULL,
        IsActive     BIT NOT NULL CONSTRAINT DF_CC_IsActive DEFAULT 1,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_CC_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_ContentCategories_CategoryName UNIQUE (CategoryName)
    );
END
GO

IF OBJECT_ID(N'dbo.Contents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Contents
    (
        ContentId       BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Contents PRIMARY KEY,
        DoctorId        INT NOT NULL,
        CategoryId      INT NULL,
        Title           NVARCHAR(250) NOT NULL,
        Slug            NVARCHAR(270) NULL,
        Description     NVARCHAR(MAX) NULL,
        ContentType     NVARCHAR(30) NOT NULL,
        Visibility      NVARCHAR(30) NOT NULL CONSTRAINT DF_Contents_Visibility DEFAULT 'Public',
        ContentStatus   NVARCHAR(30) NOT NULL CONSTRAINT DF_Contents_Status DEFAULT 'Draft',
        ThumbnailPath   NVARCHAR(500) NULL,
        AllowDownload   BIT NOT NULL CONSTRAINT DF_Contents_AllowDownload DEFAULT 0,
        PublishedAt     DATETIME2(0) NULL,
        CreatedBy       INT NOT NULL,
        CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Contents_CreatedAt DEFAULT SYSDATETIME(),
        ModifiedBy      INT NULL,
        ModifiedAt      DATETIME2(0) NULL,
        IsDeleted       BIT NOT NULL CONSTRAINT DF_Contents_IsDeleted DEFAULT 0,
        RowVersion      ROWVERSION,
        CONSTRAINT FK_Contents_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_Contents_ContentCategories FOREIGN KEY (CategoryId) REFERENCES dbo.ContentCategories(CategoryId),
        CONSTRAINT FK_Contents_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT FK_Contents_ModifiedBy FOREIGN KEY (ModifiedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT CK_Contents_Type CHECK (ContentType IN ('Video','Audio','Image','Document','Article')),
        CONSTRAINT CK_Contents_Visibility CHECK (Visibility IN ('Public','Authenticated','SelectedRole','SelectedUser','Private')),
        CONSTRAINT CK_Contents_Status CHECK (ContentStatus IN ('Draft','Pending','Published','Archived')),
        CONSTRAINT UQ_Contents_Slug UNIQUE (Slug)
    );
END
GO

IF OBJECT_ID(N'dbo.ContentFiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentFiles
    (
        FileId           BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentFiles PRIMARY KEY,
        ContentId        BIGINT NOT NULL,
        OriginalFileName NVARCHAR(255) NOT NULL,
        StoredFileName   NVARCHAR(255) NOT NULL,
        StorageProvider  NVARCHAR(30) NOT NULL CONSTRAINT DF_CF_StorageProvider DEFAULT 'Local',
        StorageKey       NVARCHAR(1000) NOT NULL, -- private storage path/key, not a public URL
        FileExtension    NVARCHAR(20) NULL,
        MimeType         NVARCHAR(150) NOT NULL,
        FileSizeBytes    BIGINT NOT NULL,
        FileChecksum     NVARCHAR(128) NULL,
        IsPrimary        BIT NOT NULL CONSTRAINT DF_CF_IsPrimary DEFAULT 0,
        UploadedBy       INT NOT NULL,
        UploadedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_CF_UploadedAt DEFAULT SYSDATETIME(),
        IsDeleted        BIT NOT NULL CONSTRAINT DF_CF_IsDeleted DEFAULT 0,
        CONSTRAINT FK_CF_Contents FOREIGN KEY (ContentId) REFERENCES dbo.Contents(ContentId),
        CONSTRAINT FK_CF_AppUsers FOREIGN KEY (UploadedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT CK_CF_FileSize CHECK (FileSizeBytes > 0),
        CONSTRAINT CK_CF_StorageProvider CHECK (StorageProvider IN ('Local','S3','AzureBlob','Other'))
    );
END
GO

IF OBJECT_ID(N'dbo.ContentAccessRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentAccessRoles
    (
        ContentAccessRoleId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentAccessRoles PRIMARY KEY,
        ContentId BIGINT NOT NULL,
        RoleId INT NOT NULL,
        CanView BIT NOT NULL CONSTRAINT DF_CAR_CanView DEFAULT 1,
        CanDownload BIT NOT NULL CONSTRAINT DF_CAR_CanDownload DEFAULT 0,
        GrantedAt DATETIME2(0) NOT NULL CONSTRAINT DF_CAR_GrantedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_CAR_Contents FOREIGN KEY (ContentId) REFERENCES dbo.Contents(ContentId),
        CONSTRAINT FK_CAR_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId),
        CONSTRAINT UQ_ContentAccessRoles UNIQUE (ContentId, RoleId)
    );
END
GO

IF OBJECT_ID(N'dbo.ContentAccessUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentAccessUsers
    (
        ContentAccessUserId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentAccessUsers PRIMARY KEY,
        ContentId BIGINT NOT NULL,
        UserId INT NOT NULL,
        CanView BIT NOT NULL CONSTRAINT DF_CAU_CanView DEFAULT 1,
        CanDownload BIT NOT NULL CONSTRAINT DF_CAU_CanDownload DEFAULT 0,
        GrantedAt DATETIME2(0) NOT NULL CONSTRAINT DF_CAU_GrantedAt DEFAULT SYSDATETIME(),
        GrantedBy INT NULL,
        CONSTRAINT FK_CAU_Contents FOREIGN KEY (ContentId) REFERENCES dbo.Contents(ContentId),
        CONSTRAINT FK_CAU_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT FK_CAU_GrantedBy FOREIGN KEY (GrantedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT UQ_ContentAccessUsers UNIQUE (ContentId, UserId)
    );
END
GO

IF OBJECT_ID(N'dbo.ContentTags', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentTags
    (
        TagId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentTags PRIMARY KEY,
        TagName NVARCHAR(80) NOT NULL,
        CONSTRAINT UQ_ContentTags_TagName UNIQUE (TagName)
    );
END
GO

IF OBJECT_ID(N'dbo.ContentTagMappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContentTagMappings
    (
        ContentId BIGINT NOT NULL,
        TagId INT NOT NULL,
        CONSTRAINT PK_ContentTagMappings PRIMARY KEY (ContentId, TagId),
        CONSTRAINT FK_CTM_Contents FOREIGN KEY (ContentId) REFERENCES dbo.Contents(ContentId),
        CONSTRAINT FK_CTM_ContentTags FOREIGN KEY (TagId) REFERENCES dbo.ContentTags(TagId)
    );
END
GO

/* =========================================================
   04. PATIENTS, APPOINTMENTS, MEDICAL RECORDS, PRESCRIPTIONS
   ========================================================= */

IF OBJECT_ID(N'dbo.Patients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Patients
    (
        PatientId      BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Patients PRIMARY KEY,
        PatientCode    NVARCHAR(30) NOT NULL,
        PatientName    NVARCHAR(200) NOT NULL,
        Gender         NVARCHAR(20) NULL,
        DateOfBirth    DATE NULL,
        Phone          NVARCHAR(25) NULL,
        Email          NVARCHAR(256) NULL,
        Address        NVARCHAR(500) NULL,
        EmergencyContactName NVARCHAR(150) NULL,
        EmergencyContactPhone NVARCHAR(25) NULL,
        CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_Patients_CreatedAt DEFAULT SYSDATETIME(),
        CreatedBy      INT NULL,
        IsActive       BIT NOT NULL CONSTRAINT DF_Patients_IsActive DEFAULT 1,
        CONSTRAINT UQ_Patients_PatientCode UNIQUE (PatientCode),
        CONSTRAINT FK_Patients_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT CK_Patients_Gender CHECK (Gender IS NULL OR Gender IN ('Male','Female','Other','PreferNotToSay'))
    );
END
GO

IF OBJECT_ID(N'dbo.Appointments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Appointments
    (
        AppointmentId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Appointments PRIMARY KEY,
        AppointmentNo NVARCHAR(40) NOT NULL,
        DoctorId      INT NOT NULL,
        PatientId     BIGINT NOT NULL,
        ChamberId     INT NOT NULL,
        AppointmentDate DATE NOT NULL,
        AppointmentTime TIME(0) NOT NULL,
        ProblemDescription NVARCHAR(1500) NULL,
        AppointmentStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_Appointments_Status DEFAULT 'Pending',
        BookingSource NVARCHAR(30) NOT NULL CONSTRAINT DF_Appointments_Source DEFAULT 'Website',
        Notes         NVARCHAR(1000) NULL,
        CreatedAt     DATETIME2(0) NOT NULL CONSTRAINT DF_Appointments_CreatedAt DEFAULT SYSDATETIME(),
        CreatedBy     INT NULL,
        ModifiedAt    DATETIME2(0) NULL,
        ModifiedBy    INT NULL,
        CONSTRAINT UQ_Appointments_AppointmentNo UNIQUE (AppointmentNo),
        CONSTRAINT FK_Appointments_Doctors FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_Appointments_Patients FOREIGN KEY (PatientId) REFERENCES dbo.Patients(PatientId),
        CONSTRAINT FK_Appointments_Chambers FOREIGN KEY (ChamberId) REFERENCES dbo.DoctorChambers(ChamberId),
        CONSTRAINT FK_Appointments_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT FK_Appointments_ModifiedBy FOREIGN KEY (ModifiedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT CK_Appointments_Status CHECK (AppointmentStatus IN ('Pending','Confirmed','Completed','Cancelled','NoShow','Rescheduled')),
        CONSTRAINT CK_Appointments_Source CHECK (BookingSource IN ('Website','Admin','Phone','Other'))
    );
END
GO

IF OBJECT_ID(N'dbo.MedicalRecords', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MedicalRecords
    (
        MedicalRecordId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MedicalRecords PRIMARY KEY,
        DoctorId        INT NOT NULL,
        PatientId       BIGINT NOT NULL,
        AppointmentId   BIGINT NULL,
        RecordDate      DATETIME2(0) NOT NULL CONSTRAINT DF_MedicalRecords_RecordDate DEFAULT SYSDATETIME(),
        ChiefComplaint  NVARCHAR(1500) NULL,
        ClinicalNotes   NVARCHAR(MAX) NULL,
        Diagnosis       NVARCHAR(1500) NULL,
        TreatmentPlan   NVARCHAR(MAX) NULL,
        FollowUpDate    DATE NULL,
        CreatedBy       INT NOT NULL,
        CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_MedicalRecords_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_MR_Doctors FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_MR_Patients FOREIGN KEY (PatientId) REFERENCES dbo.Patients(PatientId),
        CONSTRAINT FK_MR_Appointments FOREIGN KEY (AppointmentId) REFERENCES dbo.Appointments(AppointmentId),
        CONSTRAINT FK_MR_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

IF OBJECT_ID(N'dbo.Prescriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Prescriptions
    (
        PrescriptionId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Prescriptions PRIMARY KEY,
        PrescriptionNo NVARCHAR(40) NOT NULL,
        DoctorId       INT NOT NULL,
        PatientId      BIGINT NOT NULL,
        AppointmentId  BIGINT NULL,
        MedicalRecordId BIGINT NULL,
        PrescriptionDate DATETIME2(0) NOT NULL CONSTRAINT DF_Prescriptions_Date DEFAULT SYSDATETIME(),
        Diagnosis      NVARCHAR(1500) NULL,
        Advice         NVARCHAR(MAX) NULL,
        FollowUpDate   DATE NULL,
        PdfStorageKey  NVARCHAR(1000) NULL,
        CreatedBy      INT NOT NULL,
        CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_Prescriptions_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_Prescriptions_PrescriptionNo UNIQUE (PrescriptionNo),
        CONSTRAINT FK_Prescriptions_Doctors FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_Prescriptions_Patients FOREIGN KEY (PatientId) REFERENCES dbo.Patients(PatientId),
        CONSTRAINT FK_Prescriptions_Appointments FOREIGN KEY (AppointmentId) REFERENCES dbo.Appointments(AppointmentId),
        CONSTRAINT FK_Prescriptions_MedicalRecords FOREIGN KEY (MedicalRecordId) REFERENCES dbo.MedicalRecords(MedicalRecordId),
        CONSTRAINT FK_Prescriptions_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

IF OBJECT_ID(N'dbo.PrescriptionDetails', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PrescriptionDetails
    (
        PrescriptionDetailId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PrescriptionDetails PRIMARY KEY,
        PrescriptionId BIGINT NOT NULL,
        MedicineName NVARCHAR(200) NOT NULL,
        Strength NVARCHAR(80) NULL,
        Dosage NVARCHAR(100) NULL,
        Frequency NVARCHAR(100) NULL,
        Duration NVARCHAR(100) NULL,
        Instructions NVARCHAR(500) NULL,
        SortOrder INT NOT NULL CONSTRAINT DF_PD_SortOrder DEFAULT 0,
        CONSTRAINT FK_PD_Prescriptions FOREIGN KEY (PrescriptionId) REFERENCES dbo.Prescriptions(PrescriptionId)
    );
END
GO

/* =========================================================
   05. WEBSITE CMS
   ========================================================= */

IF OBJECT_ID(N'dbo.BlogPosts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BlogPosts
    (
        BlogPostId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_BlogPosts PRIMARY KEY,
        DoctorId   INT NOT NULL,
        Title      NVARCHAR(250) NOT NULL,
        Slug       NVARCHAR(270) NOT NULL,
        Summary    NVARCHAR(1000) NULL,
        Body       NVARCHAR(MAX) NOT NULL,
        FeaturedImagePath NVARCHAR(500) NULL,
        Status     NVARCHAR(20) NOT NULL CONSTRAINT DF_BlogPosts_Status DEFAULT 'Draft',
        PublishedAt DATETIME2(0) NULL,
        CreatedBy  INT NOT NULL,
        CreatedAt  DATETIME2(0) NOT NULL CONSTRAINT DF_BlogPosts_CreatedAt DEFAULT SYSDATETIME(),
        ModifiedAt DATETIME2(0) NULL,
        CONSTRAINT FK_BlogPosts_Doctors FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_BlogPosts_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.AppUsers(UserId),
        CONSTRAINT UQ_BlogPosts_Slug UNIQUE (Slug),
        CONSTRAINT CK_BlogPosts_Status CHECK (Status IN ('Draft','Pending','Published','Archived'))
    );
END
GO

IF OBJECT_ID(N'dbo.Galleries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Galleries
    (
        GalleryId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Galleries PRIMARY KEY,
        DoctorId  INT NOT NULL,
        Title     NVARCHAR(200) NOT NULL,
        Description NVARCHAR(1000) NULL,
        ImagePath NVARCHAR(500) NOT NULL,
        Visibility NVARCHAR(20) NOT NULL CONSTRAINT DF_Galleries_Visibility DEFAULT 'Public',
        IsActive  BIT NOT NULL CONSTRAINT DF_Galleries_IsActive DEFAULT 1,
        SortOrder INT NOT NULL CONSTRAINT DF_Galleries_SortOrder DEFAULT 0,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Galleries_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT FK_Galleries_Doctors FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT CK_Galleries_Visibility CHECK (Visibility IN ('Public','Private'))
    );
END
GO

IF OBJECT_ID(N'dbo.ContactMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContactMessages
    (
        ContactMessageId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContactMessages PRIMARY KEY,
        SenderName   NVARCHAR(150) NOT NULL,
        SenderEmail  NVARCHAR(256) NULL,
        SenderPhone  NVARCHAR(25) NULL,
        Subject      NVARCHAR(250) NULL,
        Message      NVARCHAR(3000) NOT NULL,
        IsRead       BIT NOT NULL CONSTRAINT DF_ContactMessages_IsRead DEFAULT 0,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_ContactMessages_CreatedAt DEFAULT SYSDATETIME()
    );
END
GO

IF OBJECT_ID(N'dbo.WebsiteSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WebsiteSettings
    (
        SettingId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WebsiteSettings PRIMARY KEY,
        SettingKey  NVARCHAR(150) NOT NULL,
        SettingValue NVARCHAR(MAX) NULL,
        Description NVARCHAR(300) NULL,
        ModifiedAt  DATETIME2(0) NULL,
        ModifiedBy  INT NULL,
        CONSTRAINT UQ_WebsiteSettings_SettingKey UNIQUE (SettingKey),
        CONSTRAINT FK_WebsiteSettings_ModifiedBy FOREIGN KEY (ModifiedBy) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

/* =========================================================
   06. AUDIT LOGS
   ========================================================= */

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs
    (
        AuditId      BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        UserId       INT NULL,
        TableName    NVARCHAR(150) NOT NULL,
        RecordId     NVARCHAR(100) NULL,
        ActionType   NVARCHAR(50) NOT NULL,
        OldValue     NVARCHAR(MAX) NULL,
        NewValue     NVARCHAR(MAX) NULL,
        IpAddress    NVARCHAR(45) NULL,
        ActionDate   DATETIME2(0) NOT NULL CONSTRAINT DF_AuditLogs_ActionDate DEFAULT SYSDATETIME(),
        CONSTRAINT FK_AuditLogs_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId)
    );
END
GO

/* =========================================================
   07. INDEXES
   ========================================================= */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserRoles_UserId' AND object_id = OBJECT_ID(N'dbo.UserRoles'))
    CREATE INDEX IX_UserRoles_UserId ON dbo.UserRoles(UserId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RolePermissions_RoleId' AND object_id = OBJECT_ID(N'dbo.RolePermissions'))
    CREATE INDEX IX_RolePermissions_RoleId ON dbo.RolePermissions(RoleId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RoleMenuPermissions_RoleId' AND object_id = OBJECT_ID(N'dbo.RoleMenuPermissions'))
    CREATE INDEX IX_RoleMenuPermissions_RoleId ON dbo.RoleMenuPermissions(RoleId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Contents_PublicListing' AND object_id = OBJECT_ID(N'dbo.Contents'))
    CREATE INDEX IX_Contents_PublicListing ON dbo.Contents(ContentStatus, Visibility, PublishedAt)
    INCLUDE (Title, ContentType, CategoryId, DoctorId)
    WHERE IsDeleted = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentFiles_ContentId' AND object_id = OBJECT_ID(N'dbo.ContentFiles'))
    CREATE INDEX IX_ContentFiles_ContentId ON dbo.ContentFiles(ContentId) WHERE IsDeleted = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentAccessRoles_ContentId' AND object_id = OBJECT_ID(N'dbo.ContentAccessRoles'))
    CREATE INDEX IX_ContentAccessRoles_ContentId ON dbo.ContentAccessRoles(ContentId, RoleId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentAccessUsers_UserId' AND object_id = OBJECT_ID(N'dbo.ContentAccessUsers'))
    CREATE INDEX IX_ContentAccessUsers_UserId ON dbo.ContentAccessUsers(UserId, ContentId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Appointments_DoctorDateStatus' AND object_id = OBJECT_ID(N'dbo.Appointments'))
    CREATE INDEX IX_Appointments_DoctorDateStatus ON dbo.Appointments(DoctorId, AppointmentDate, AppointmentStatus)
    INCLUDE (PatientId, ChamberId, AppointmentTime);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Appointments_PatientId' AND object_id = OBJECT_ID(N'dbo.Appointments'))
    CREATE INDEX IX_Appointments_PatientId ON dbo.Appointments(PatientId, AppointmentDate DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MedicalRecords_PatientDate' AND object_id = OBJECT_ID(N'dbo.MedicalRecords'))
    CREATE INDEX IX_MedicalRecords_PatientDate ON dbo.MedicalRecords(PatientId, RecordDate DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_UserDate' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE INDEX IX_AuditLogs_UserDate ON dbo.AuditLogs(UserId, ActionDate DESC);
GO

/* =========================================================
   08. SEED DATA: ROLES, PERMISSIONS, MENUS, CATEGORIES
   ========================================================= */

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NormalizedRoleName = N'SUPERADMIN')
    INSERT dbo.Roles (RoleName, NormalizedRoleName, Description, IsSystemRole)
    VALUES (N'Super Admin', N'SUPERADMIN', N'Full system access', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NormalizedRoleName = N'DOCTOR')
    INSERT dbo.Roles (RoleName, NormalizedRoleName, Description, IsSystemRole)
    VALUES (N'Doctor', N'DOCTOR', N'Doctor profile and practice management', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NormalizedRoleName = N'ASSISTANT')
    INSERT dbo.Roles (RoleName, NormalizedRoleName, Description, IsSystemRole)
    VALUES (N'Assistant', N'ASSISTANT', N'Appointment and patient assistance', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NormalizedRoleName = N'CONTENTMANAGER')
    INSERT dbo.Roles (RoleName, NormalizedRoleName, Description, IsSystemRole)
    VALUES (N'Content Manager', N'CONTENTMANAGER', N'Manages website content', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE NormalizedRoleName = N'PATIENT')
    INSERT dbo.Roles (RoleName, NormalizedRoleName, Description, IsSystemRole)
    VALUES (N'Patient', N'PATIENT', N'Patient portal access', 1);
GO

;WITH PermissionSeed AS
(
    SELECT *
    FROM (VALUES
      (N'View Dashboard',N'DASHBOARD.VIEW',N'Dashboard'),
      (N'View Users',N'USERS.VIEW',N'Users'), (N'Add Users',N'USERS.ADD',N'Users'),
      (N'Edit Users',N'USERS.EDIT',N'Users'), (N'Delete Users',N'USERS.DELETE',N'Users'),
      (N'View Roles',N'ROLES.VIEW',N'Roles'), (N'Manage Roles',N'ROLES.MANAGE',N'Roles'),
      (N'View Menus',N'MENUS.VIEW',N'Menus'), (N'Manage Menus',N'MENUS.MANAGE',N'Menus'),
      (N'View Doctor Profile',N'DOCTOR.VIEW',N'Doctor'), (N'Manage Doctor Profile',N'DOCTOR.MANAGE',N'Doctor'),
      (N'View Content',N'CONTENT.VIEW',N'Content'), (N'Add Content',N'CONTENT.ADD',N'Content'),
      (N'Edit Content',N'CONTENT.EDIT',N'Content'), (N'Delete Content',N'CONTENT.DELETE',N'Content'),
      (N'Publish Content',N'CONTENT.PUBLISH',N'Content'), (N'Manage Content Access',N'CONTENT.ACCESS',N'Content'),
      (N'View Patients',N'PATIENTS.VIEW',N'Patients'), (N'Manage Patients',N'PATIENTS.MANAGE',N'Patients'),
      (N'View Appointments',N'APPOINTMENTS.VIEW',N'Appointments'), (N'Manage Appointments',N'APPOINTMENTS.MANAGE',N'Appointments'),
      (N'View Prescriptions',N'PRESCRIPTIONS.VIEW',N'Prescriptions'), (N'Manage Prescriptions',N'PRESCRIPTIONS.MANAGE',N'Prescriptions'),
      (N'View Reports',N'REPORTS.VIEW',N'Reports'), (N'Export Reports',N'REPORTS.EXPORT',N'Reports'),
      (N'Manage Website',N'WEBSITE.MANAGE',N'Website')
    ) AS V(PermissionName, PermissionCode, ModuleName)
)
INSERT dbo.Permissions (PermissionName, PermissionCode, ModuleName)
SELECT S.PermissionName, S.PermissionCode, S.ModuleName
FROM PermissionSeed S
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.Permissions P WHERE P.PermissionCode = S.PermissionCode
);
GO

;WITH MenuSeed AS
(
    SELECT *
    FROM (VALUES
      (N'Dashboard',N'DASHBOARD',N'/Dashboard/Index',N'bi bi-speedometer2',1),
      (N'Security',N'SECURITY',NULL,N'bi bi-shield-lock',2),
      (N'Users',N'USERS',N'/Users/Index',N'bi bi-people',1),
      (N'Roles',N'ROLES',N'/Roles/Index',N'bi bi-person-badge',2),
      (N'Menus & Permissions',N'MENUS',N'/Menus/Index',N'bi bi-list',3),
      (N'Doctor Profile',N'DOCTOR',N'/Doctor/Index',N'bi bi-person-vcard',3),
      (N'Content Management',N'CONTENT',N'/Content/Index',N'bi bi-collection-play',4),
      (N'Patients',N'PATIENTS',N'/Patient/Index',N'bi bi-person-heart',5),
      (N'Appointments',N'APPOINTMENTS',N'/Appointment/Index',N'bi bi-calendar-check',6),
      (N'Appointment Requests',N'APPOINTMENT_REQUESTS',N'/AppointmentRequest/Index',N'bi bi-inbox',7),
      (N'Prescriptions',N'PRESCRIPTIONS',N'/Prescription/Index',N'bi bi-file-medical',8),
      (N'Reports',N'REPORTS',N'/Reports/Index',N'bi bi-bar-chart',9),
      (N'Website Settings',N'WEBSITE',N'/WebsiteSettings/Index',N'bi bi-gear',10)
    ) AS V(MenuName, MenuCode, MenuUrl, Icon, SortOrder)
)
INSERT dbo.Menus (MenuName, MenuCode, MenuUrl, Icon, SortOrder)
SELECT S.MenuName, S.MenuCode, S.MenuUrl, S.Icon, S.SortOrder
FROM MenuSeed S
WHERE NOT EXISTS (SELECT 1 FROM dbo.Menus M WHERE M.MenuCode = S.MenuCode);
GO

-- Make Security the parent of Users, Roles and Menus.
UPDATE ChildMenu
SET ParentMenuId = ParentMenu.MenuId
FROM dbo.Menus ChildMenu
CROSS JOIN dbo.Menus ParentMenu
WHERE ParentMenu.MenuCode = N'SECURITY'
  AND ChildMenu.MenuCode IN (N'USERS', N'ROLES', N'MENUS')
  AND ChildMenu.ParentMenuId IS NULL;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.ContentCategories WHERE CategoryName = N'Spine Surgery')
    INSERT dbo.ContentCategories(CategoryName, Description) VALUES (N'Spine Surgery', N'Spine-related educational content');

IF NOT EXISTS (SELECT 1 FROM dbo.ContentCategories WHERE CategoryName = N'Orthopaedics')
    INSERT dbo.ContentCategories(CategoryName, Description) VALUES (N'Orthopaedics', N'Orthopaedic educational content');

IF NOT EXISTS (SELECT 1 FROM dbo.ContentCategories WHERE CategoryName = N'Patient Education')
    INSERT dbo.ContentCategories(CategoryName, Description) VALUES (N'Patient Education', N'General patient education');

IF NOT EXISTS (SELECT 1 FROM dbo.ContentCategories WHERE CategoryName = N'Research & Publications')
    INSERT dbo.ContentCategories(CategoryName, Description) VALUES (N'Research & Publications', N'Research papers and publications');
GO

/* Grant all current permissions and menu actions to Super Admin role. */
DECLARE @SuperAdminRoleId INT =
(
    SELECT RoleId FROM dbo.Roles WHERE NormalizedRoleName = N'SUPERADMIN'
);

INSERT dbo.RolePermissions (RoleId, PermissionId, IsAllowed)
SELECT @SuperAdminRoleId, P.PermissionId, 1
FROM dbo.Permissions P
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.RolePermissions RP
    WHERE RP.RoleId = @SuperAdminRoleId AND RP.PermissionId = P.PermissionId
);

INSERT dbo.RoleMenuPermissions (RoleId, MenuId, CanView, CanAdd, CanEdit, CanDelete, CanExport)
SELECT @SuperAdminRoleId, M.MenuId, 1, 1, 1, 1, 1
FROM dbo.Menus M
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.RoleMenuPermissions RMP
    WHERE RMP.RoleId = @SuperAdminRoleId AND RMP.MenuId = M.MenuId
);
GO

/* =========================================================
   09. STORED PROCEDURES
   ========================================================= */

CREATE OR ALTER PROCEDURE dbo.usp_GetUserRoles
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT R.RoleId, R.RoleName, R.NormalizedRoleName
    FROM dbo.UserRoles UR
    INNER JOIN dbo.Roles R ON R.RoleId = UR.RoleId
    WHERE UR.UserId = @UserId
      AND R.IsActive = 1;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetAuthorizedMenus
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH UserRoleIds AS
    (
        SELECT UR.RoleId
        FROM dbo.UserRoles UR
        INNER JOIN dbo.Roles R ON R.RoleId = UR.RoleId AND R.IsActive = 1
        WHERE UR.UserId = @UserId
    ),
    AllowedMenus AS
    (
        SELECT
            M.MenuId,
            M.ParentMenuId,
            M.MenuName,
            M.MenuCode,
            M.MenuUrl,
            M.Icon,
            M.SortOrder,
            CAST(MAX(CAST(RMP.CanView AS INT)) AS BIT) AS CanView,
            CAST(MAX(CAST(RMP.CanAdd AS INT)) AS BIT) AS CanAdd,
            CAST(MAX(CAST(RMP.CanEdit AS INT)) AS BIT) AS CanEdit,
            CAST(MAX(CAST(RMP.CanDelete AS INT)) AS BIT) AS CanDelete,
            CAST(MAX(CAST(RMP.CanExport AS INT)) AS BIT) AS CanExport
        FROM dbo.Menus M
        INNER JOIN dbo.RoleMenuPermissions RMP ON RMP.MenuId = M.MenuId
        INNER JOIN UserRoleIds UR ON UR.RoleId = RMP.RoleId
        WHERE M.IsActive = 1
          AND M.IsVisible = 1
          AND RMP.CanView = 1
        GROUP BY M.MenuId, M.ParentMenuId, M.MenuName, M.MenuCode,
                 M.MenuUrl, M.Icon, M.SortOrder
    )
    SELECT *
    FROM AllowedMenus
    ORDER BY ISNULL(ParentMenuId, MenuId), SortOrder, MenuName;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetContentForUser
    @ContentId BIGINT,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /*
      This procedure is a helper, not a replacement for API authorization.
      The application must also validate account status and ownership rules.
      Super Admin and Doctor ownership rules should be checked by the service.
    */
    SELECT C.ContentId, C.DoctorId, C.Title, C.Description, C.ContentType,
           C.Visibility, C.ContentStatus, C.AllowDownload, C.PublishedAt
    FROM dbo.Contents C
    WHERE C.ContentId = @ContentId
      AND C.IsDeleted = 0
      AND C.ContentStatus = N'Published'
      AND
      (
          C.Visibility = N'Public'
          OR
          (
              C.Visibility = N'Authenticated'
              AND @UserId IS NOT NULL
              AND EXISTS (SELECT 1 FROM dbo.AppUsers U WHERE U.UserId = @UserId AND U.IsActive = 1 AND U.IsDeleted = 0)
          )
          OR
          (
              C.Visibility = N'SelectedUser'
              AND @UserId IS NOT NULL
              AND EXISTS
              (
                  SELECT 1 FROM dbo.ContentAccessUsers CAU
                  WHERE CAU.ContentId = C.ContentId
                    AND CAU.UserId = @UserId
                    AND CAU.CanView = 1
              )
          )
          OR
          (
              C.Visibility = N'SelectedRole'
              AND @UserId IS NOT NULL
              AND EXISTS
              (
                  SELECT 1
                  FROM dbo.ContentAccessRoles CAR
                  INNER JOIN dbo.UserRoles UR ON UR.RoleId = CAR.RoleId
                  WHERE CAR.ContentId = C.ContentId
                    AND UR.UserId = @UserId
                    AND CAR.CanView = 1
              )
          )
      );
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardSummary
    @DoctorId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        (SELECT COUNT_BIG(*) FROM dbo.Patients) AS TotalPatients,
        (SELECT COUNT_BIG(*) FROM dbo.Appointments WHERE DoctorId = @DoctorId) AS TotalAppointments,
        (SELECT COUNT_BIG(*) FROM dbo.Appointments
          WHERE DoctorId = @DoctorId AND AppointmentDate = CONVERT(date, SYSDATETIME())
            AND AppointmentStatus IN ('Pending','Confirmed')) AS TodaysAppointments,
        (SELECT COUNT_BIG(*) FROM dbo.Appointments
          WHERE DoctorId = @DoctorId AND AppointmentStatus = 'Pending') AS PendingAppointments,
        (SELECT COUNT_BIG(*) FROM dbo.Contents
          WHERE DoctorId = @DoctorId AND IsDeleted = 0 AND ContentStatus = 'Published') AS PublishedContents;
END
GO

/* =========================================================
   10. QUICK VERIFICATION
   ========================================================= */

SELECT N'Roles' AS TableName, COUNT(*) AS TotalRows FROM dbo.Roles
UNION ALL SELECT N'Permissions', COUNT(*) FROM dbo.Permissions
UNION ALL SELECT N'Menus', COUNT(*) FROM dbo.Menus
UNION ALL SELECT N'ContentCategories', COUNT(*) FROM dbo.ContentCategories;

PRINT 'MediConnect_DB database setup completed successfully.';
PRINT 'Create the first Super Admin through the application using secure password hashing.';
/*
  ============================================================
  PHASE 02 - FINAL IMPROVEMENTS (IDEMPOTENT)
  Database: MediConnect_DB
  NOTE: This section is appended to the original setup script.
        It does not drop existing objects.
  ============================================================
*/

USE MediConnect_DB;
GO

SET XACT_ABORT ON;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

BEGIN TRY
    BEGIN TRANSACTION;

    /* =========================================================
       1. PATIENT <-> APPUSER RELATIONSHIP
       ========================================================= */
    IF COL_LENGTH(N'dbo.Patients', N'UserId') IS NULL
    BEGIN
        ALTER TABLE dbo.Patients ADD UserId INT NULL;
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_Patients_AppUsers_UserId'
          AND parent_object_id = OBJECT_ID(N'dbo.Patients')
    )
    BEGIN
        EXEC(N'ALTER TABLE dbo.Patients ADD CONSTRAINT FK_Patients_AppUsers_UserId FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId);');
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_Patients_UserId'
          AND object_id = OBJECT_ID(N'dbo.Patients')
    )
    BEGIN
        EXEC(N'CREATE UNIQUE INDEX UX_Patients_UserId ON dbo.Patients(UserId) WHERE UserId IS NOT NULL;');
    END

    /* =========================================================
       2. DOCTOR <-> CHAMBER RELATIONSHIP
       ========================================================= */
    IF NOT EXISTS
    (
        SELECT 1 FROM sys.key_constraints
        WHERE name = N'UQ_DoctorChambers_DoctorId_ChamberId'
          AND parent_object_id = OBJECT_ID(N'dbo.DoctorChambers')
    )
    BEGIN
        ALTER TABLE dbo.DoctorChambers
            ADD CONSTRAINT UQ_DoctorChambers_DoctorId_ChamberId
            UNIQUE (DoctorId, ChamberId);
    END

    IF EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_DSch_DoctorChambers'
          AND parent_object_id = OBJECT_ID(N'dbo.DoctorSchedules')
    )
    BEGIN
        ALTER TABLE dbo.DoctorSchedules
            DROP CONSTRAINT FK_DSch_DoctorChambers;
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_DSch_DoctorChambers_Doctor'
          AND parent_object_id = OBJECT_ID(N'dbo.DoctorSchedules')
    )
    BEGIN
        EXEC(N'ALTER TABLE dbo.DoctorSchedules ADD CONSTRAINT FK_DSch_DoctorChambers_Doctor FOREIGN KEY (DoctorId, ChamberId) REFERENCES dbo.DoctorChambers(DoctorId, ChamberId);');
    END

    /* =========================================================
       3. DOCTOR SCHEDULE VALIDATION
       ========================================================= */
    IF OBJECT_ID(N'dbo.trg_DoctorSchedules_NoOverlap', N'TR') IS NULL
    BEGIN
        EXEC(N'
        CREATE TRIGGER dbo.trg_DoctorSchedules_NoOverlap
        ON dbo.DoctorSchedules
        AFTER INSERT, UPDATE
        AS
        BEGIN
            SET NOCOUNT ON;

            IF EXISTS
            (
                SELECT 1
                FROM inserted i
                INNER JOIN dbo.DoctorSchedules s
                    ON s.DoctorId = i.DoctorId
                   AND s.DayOfWeek = i.DayOfWeek
                   AND s.ScheduleId <> i.ScheduleId
                WHERE i.IsActive = 1
                  AND s.IsActive = 1
                  AND i.StartTime < s.EndTime
                  AND s.StartTime < i.EndTime
            )
            BEGIN
                RAISERROR(N''Overlapping doctor schedule detected.'', 16, 1);
                ROLLBACK TRANSACTION;
                RETURN;
            END

            IF EXISTS
            (
                SELECT 1
                FROM inserted i
                INNER JOIN dbo.DoctorChambers c
                    ON c.ChamberId = i.ChamberId
                WHERE c.IsActive = 0
            )
            BEGIN
                RAISERROR(N''Schedule cannot reference an inactive chamber.'', 16, 1);
                ROLLBACK TRANSACTION;
                RETURN;
            END
        END');
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DSch_Time' AND parent_object_id = OBJECT_ID(N'dbo.DoctorSchedules'))
    BEGIN
        ALTER TABLE dbo.DoctorSchedules
            ADD CONSTRAINT CK_DSch_Time CHECK (EndTime > StartTime);
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DSch_Day' AND parent_object_id = OBJECT_ID(N'dbo.DoctorSchedules'))
    BEGIN
        ALTER TABLE dbo.DoctorSchedules
            ADD CONSTRAINT CK_DSch_Day CHECK (DayOfWeek BETWEEN 1 AND 7);
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DSch_MaxPatients' AND parent_object_id = OBJECT_ID(N'dbo.DoctorSchedules'))
    BEGIN
        ALTER TABLE dbo.DoctorSchedules
            ADD CONSTRAINT CK_DSch_MaxPatients CHECK (MaxPatients IS NULL OR MaxPatients > 0);
    END

    /* =========================================================
       4. SAFE APPOINTMENT DOUBLE-BOOKING PREVENTION
       ========================================================= */
    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_Appointments_DoctorSlot_Active'
          AND object_id = OBJECT_ID(N'dbo.Appointments')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_Appointments_DoctorSlot_Active
            ON dbo.Appointments (DoctorId, ChamberId, AppointmentDate, AppointmentTime)
            WHERE AppointmentStatus IN (N'Pending', N'Confirmed', N'Rescheduled');
    END

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name = N'UX_Appointments_PatientSlot_Active'
          AND object_id = OBJECT_ID(N'dbo.Appointments')
    )
    BEGIN
        CREATE UNIQUE INDEX UX_Appointments_PatientSlot_Active
            ON dbo.Appointments (PatientId, AppointmentDate, AppointmentTime)
            WHERE AppointmentStatus IN (N'Pending', N'Confirmed', N'Rescheduled');
    END

    /* =========================================================
       5. ADDITIONAL CONSTRAINTS
       ========================================================= */
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_AppUsers_Email' AND parent_object_id = OBJECT_ID(N'dbo.AppUsers'))
    BEGIN
        ALTER TABLE dbo.AppUsers
            ADD CONSTRAINT CK_AppUsers_Email
            CHECK (Email LIKE N'%_@_%._%');
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Patients_PatientCode' AND parent_object_id = OBJECT_ID(N'dbo.Patients'))
    BEGIN
        ALTER TABLE dbo.Patients
            ADD CONSTRAINT CK_Patients_PatientCode
            CHECK (LEN(PatientCode) > 0);
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Contents_Status' AND parent_object_id = OBJECT_ID(N'dbo.Contents'))
    BEGIN
        ALTER TABLE dbo.Contents
            ADD CONSTRAINT CK_Contents_Status
            CHECK (ContentStatus IN (N'Draft', N'Pending', N'Published', N'Archived'));
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Contents_Visibility' AND parent_object_id = OBJECT_ID(N'dbo.Contents'))
    BEGIN
        ALTER TABLE dbo.Contents
            ADD CONSTRAINT CK_Contents_Visibility
            CHECK (Visibility IN (N'Public', N'Authenticated', N'SelectedRole', N'SelectedUser', N'Private'));
    END

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Contents_Type' AND parent_object_id = OBJECT_ID(N'dbo.Contents'))
    BEGIN
        ALTER TABLE dbo.Contents
            ADD CONSTRAINT CK_Contents_Type
            CHECK (ContentType IN (N'Video', N'Audio', N'Image', N'Document', N'Article'));
    END

    /* =========================================================
       6. FOREIGN KEY SUPPORTING INDEXES
       ========================================================= */
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorQualifications_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorQualifications'))
        CREATE INDEX IX_DoctorQualifications_DoctorId ON dbo.DoctorQualifications(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorExperiences_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorExperiences'))
        CREATE INDEX IX_DoctorExperiences_DoctorId ON dbo.DoctorExperiences(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorSpecializations_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorSpecializations'))
        CREATE INDEX IX_DoctorSpecializations_DoctorId ON dbo.DoctorSpecializations(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorTrainings_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorTrainings'))
        CREATE INDEX IX_DoctorTrainings_DoctorId ON dbo.DoctorTrainings(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorAwards_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorAwards'))
        CREATE INDEX IX_DoctorAwards_DoctorId ON dbo.DoctorAwards(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorChambers_DoctorId_IsActive' AND object_id = OBJECT_ID(N'dbo.DoctorChambers'))
        CREATE INDEX IX_DoctorChambers_DoctorId_IsActive ON dbo.DoctorChambers(DoctorId, IsActive);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorSchedules_DoctorId_Day' AND object_id = OBJECT_ID(N'dbo.DoctorSchedules'))
        CREATE INDEX IX_DoctorSchedules_DoctorId_Day ON dbo.DoctorSchedules(DoctorId, DayOfWeek, IsActive);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DoctorServices_DoctorId' AND object_id = OBJECT_ID(N'dbo.DoctorServices'))
        CREATE INDEX IX_DoctorServices_DoctorId ON dbo.DoctorServices(DoctorId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Contents_DoctorId_Status' AND object_id = OBJECT_ID(N'dbo.Contents'))
        CREATE INDEX IX_Contents_DoctorId_Status ON dbo.Contents(DoctorId, ContentStatus, Visibility);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Contents_CategoryId' AND object_id = OBJECT_ID(N'dbo.Contents'))
        CREATE INDEX IX_Contents_CategoryId ON dbo.Contents(CategoryId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentFiles_ContentId_Active' AND object_id = OBJECT_ID(N'dbo.ContentFiles'))
        CREATE INDEX IX_ContentFiles_ContentId_Active ON dbo.ContentFiles(ContentId) WHERE IsDeleted = 0;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentAccessUsers_ContentId' AND object_id = OBJECT_ID(N'dbo.ContentAccessUsers'))
        CREATE INDEX IX_ContentAccessUsers_ContentId ON dbo.ContentAccessUsers(ContentId, UserId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ContentTagMappings_TagId' AND object_id = OBJECT_ID(N'dbo.ContentTagMappings'))
        CREATE INDEX IX_ContentTagMappings_TagId ON dbo.ContentTagMappings(TagId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Patients_CreatedBy' AND object_id = OBJECT_ID(N'dbo.Patients'))
        CREATE INDEX IX_Patients_CreatedBy ON dbo.Patients(CreatedBy);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MedicalRecords_DoctorId' AND object_id = OBJECT_ID(N'dbo.MedicalRecords'))
        CREATE INDEX IX_MedicalRecords_DoctorId ON dbo.MedicalRecords(DoctorId, PatientId, RecordDate DESC);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Prescriptions_DoctorId' AND object_id = OBJECT_ID(N'dbo.Prescriptions'))
        CREATE INDEX IX_Prescriptions_DoctorId ON dbo.Prescriptions(DoctorId, PatientId, PrescriptionDate DESC);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PrescriptionDetails_PrescriptionId' AND object_id = OBJECT_ID(N'dbo.PrescriptionDetails'))
        CREATE INDEX IX_PrescriptionDetails_PrescriptionId ON dbo.PrescriptionDetails(PrescriptionId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BlogPosts_DoctorId' AND object_id = OBJECT_ID(N'dbo.BlogPosts'))
        CREATE INDEX IX_BlogPosts_DoctorId ON dbo.BlogPosts(DoctorId, Status);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Galleries_DoctorId' AND object_id = OBJECT_ID(N'dbo.Galleries'))
        CREATE INDEX IX_Galleries_DoctorId ON dbo.Galleries(DoctorId, IsActive);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserRoles_RoleId' AND object_id = OBJECT_ID(N'dbo.UserRoles'))
        CREATE INDEX IX_UserRoles_RoleId ON dbo.UserRoles(RoleId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RolePermissions_PermissionId' AND object_id = OBJECT_ID(N'dbo.RolePermissions'))
        CREATE INDEX IX_RolePermissions_PermissionId ON dbo.RolePermissions(PermissionId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RoleMenuPermissions_MenuId' AND object_id = OBJECT_ID(N'dbo.RoleMenuPermissions'))
        CREATE INDEX IX_RoleMenuPermissions_MenuId ON dbo.RoleMenuPermissions(MenuId);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PasswordResetTokens_UserId' AND object_id = OBJECT_ID(N'dbo.PasswordResetTokens'))
        CREATE INDEX IX_PasswordResetTokens_UserId ON dbo.PasswordResetTokens(UserId, ExpiresAt);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LoginHistories_UserId' AND object_id = OBJECT_ID(N'dbo.LoginHistories'))
        CREATE INDEX IX_LoginHistories_UserId ON dbo.LoginHistories(UserId, LoginAt DESC);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_Table_Record' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
        CREATE INDEX IX_AuditLogs_Table_Record ON dbo.AuditLogs(TableName, RecordId, ActionDate DESC);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_ActionDate' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
        CREATE INDEX IX_AuditLogs_ActionDate ON dbo.AuditLogs(ActionDate DESC);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* =========================================================
   7. DOCTOR-SCOPED ACCESS PROCEDURES
   ========================================================= */
CREATE OR ALTER PROCEDURE dbo.usp_GetDoctorDashboard
        @DoctorId INT
    AS
    BEGIN
        SET NOCOUNT ON;

        SELECT
            (SELECT COUNT_BIG(*) FROM dbo.Patients) AS TotalPatients,
            (SELECT COUNT_BIG(*) FROM dbo.Appointments WHERE DoctorId = @DoctorId) AS TotalAppointments,
            (SELECT COUNT_BIG(*) FROM dbo.Appointments
                WHERE DoctorId = @DoctorId
                  AND AppointmentDate = CONVERT(date, SYSDATETIME())
                  AND AppointmentStatus IN (N'Pending', N'Confirmed')) AS TodaysAppointments,
            (SELECT COUNT_BIG(*) FROM dbo.Appointments
                WHERE DoctorId = @DoctorId
                  AND AppointmentStatus = N'Pending') AS PendingAppointments,
            (SELECT COUNT_BIG(*) FROM dbo.Appointments
                WHERE DoctorId = @DoctorId
                  AND AppointmentStatus = N'Completed') AS CompletedAppointments,
            (SELECT COUNT_BIG(*) FROM dbo.Contents
                WHERE DoctorId = @DoctorId
                  AND IsDeleted = 0
                  AND ContentStatus = N'Published') AS PublishedContents,
            (SELECT COUNT_BIG(*) FROM dbo.MedicalRecords
                WHERE DoctorId = @DoctorId) AS TotalMedicalRecords,
            (SELECT COUNT_BIG(*) FROM dbo.Prescriptions
                WHERE DoctorId = @DoctorId) AS TotalPrescriptions;
    END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetMedicalRecordsByDoctor
        @DoctorId INT,
        @PatientId BIGINT = NULL
    AS
    BEGIN
        SET NOCOUNT ON;

        SELECT MedicalRecordId, DoctorId, PatientId, AppointmentId, RecordDate,
               ChiefComplaint, ClinicalNotes, Diagnosis, TreatmentPlan, FollowUpDate,
               CreatedBy, CreatedAt
        FROM dbo.MedicalRecords
        WHERE DoctorId = @DoctorId
          AND (@PatientId IS NULL OR PatientId = @PatientId)
        ORDER BY RecordDate DESC;
    END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetPrescriptionsByDoctor
        @DoctorId INT,
        @PatientId BIGINT = NULL
    AS
    BEGIN
        SET NOCOUNT ON;

        SELECT PrescriptionId, PrescriptionNo, DoctorId, PatientId, AppointmentId,
               MedicalRecordId, PrescriptionDate, Diagnosis, Advice, FollowUpDate,
               PdfStorageKey, CreatedBy, CreatedAt
        FROM dbo.Prescriptions
        WHERE DoctorId = @DoctorId
          AND (@PatientId IS NULL OR PatientId = @PatientId)
        ORDER BY PrescriptionDate DESC;
    END
GO

/* =========================================================
   8. CONTENT AUTHORIZATION REVIEW
   Enforcement remains in the API authorization layer.
   ========================================================= */

/* =========================================================
   9. VERIFICATION (NON-DESTRUCTIVE)
   ========================================================= */
BEGIN TRY
    BEGIN TRANSACTION;

    SELECT N'Tables' AS Metric, COUNT(*) AS Total
    FROM sys.tables
    WHERE is_ms_shipped = 0;

    SELECT N'ForeignKeys' AS Metric, COUNT(*) AS Total
    FROM sys.foreign_keys;

    SELECT N'Indexes' AS Metric, COUNT(*) AS Total
    FROM sys.indexes i
    JOIN sys.tables t ON t.object_id = i.object_id
    WHERE t.is_ms_shipped = 0
      AND i.is_disabled = 0;

    PRINT N'MediConnect_DB Phase 02 improvements applied successfully.';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO









