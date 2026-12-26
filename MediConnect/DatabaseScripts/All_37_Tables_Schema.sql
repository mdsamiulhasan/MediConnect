-- MediConnect - All 37 Tables (CREATE TABLE scripts)
-- Extracted from project SQL scripts
-- Sources:
--   - MediConnect/DoctorHub_DB_Full_Setup.sql (35 tables)
--   - MediConnect/MediConnect_DB_Phase03_Auth_Schema.sql (RefreshTokens)
--   - MediConnect/DatabaseScripts/Phase13_Notifications_Idempotent.sql (Notifications)
-- Generated: 2026-12-07

-- 1. AppUsers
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

-- 2. Roles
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

-- 3. UserRoles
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

-- 4. Permissions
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

-- 5. RolePermissions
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

-- 6. Menus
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

-- 7. RoleMenuPermissions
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

-- 8. PasswordResetTokens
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

-- 9. LoginHistories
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

-- 10. DoctorProfiles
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

-- 11. DoctorQualifications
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

-- 12. DoctorExperiences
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

-- 13. DoctorSpecializations
    CREATE TABLE dbo.DoctorSpecializations
    (
        SpecializationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DoctorSpecializations PRIMARY KEY,
        DoctorId         INT NOT NULL,
        SpecializationName NVARCHAR(200) NOT NULL,
        Description      NVARCHAR(500) NULL,
        CONSTRAINT FK_DS_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId)
    );

-- 14. DoctorTrainings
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

-- 15. DoctorAwards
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

-- 16. DoctorChambers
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

-- 17. DoctorSchedules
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

-- 18. DoctorServices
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

-- 19. ContentCategories
    CREATE TABLE dbo.ContentCategories
    (
        CategoryId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentCategories PRIMARY KEY,
        CategoryName NVARCHAR(150) NOT NULL,
        Description  NVARCHAR(500) NULL,
        IsActive     BIT NOT NULL CONSTRAINT DF_CC_IsActive DEFAULT 1,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_CC_CreatedAt DEFAULT SYSDATETIME(),
        CONSTRAINT UQ_ContentCategories_CategoryName UNIQUE (CategoryName)
    );

-- 20. Contents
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

-- 21. ContentFiles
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

-- 22. ContentAccessRoles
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

-- 23. ContentAccessUsers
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

-- 24. ContentTags
    CREATE TABLE dbo.ContentTags
    (
        TagId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContentTags PRIMARY KEY,
        TagName NVARCHAR(80) NOT NULL,
        CONSTRAINT UQ_ContentTags_TagName UNIQUE (TagName)
    );

-- 25. ContentTagMappings
    CREATE TABLE dbo.ContentTagMappings
    (
        ContentId BIGINT NOT NULL,
        TagId INT NOT NULL,
        CONSTRAINT PK_ContentTagMappings PRIMARY KEY (ContentId, TagId),
        CONSTRAINT FK_CTM_Contents FOREIGN KEY (ContentId) REFERENCES dbo.Contents(ContentId),
        CONSTRAINT FK_CTM_ContentTags FOREIGN KEY (TagId) REFERENCES dbo.ContentTags(TagId)
    );

-- 26. Patients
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

-- 27. Appointments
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

-- 28. MedicalRecords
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

-- 29. Prescriptions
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

-- 30. PrescriptionDetails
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

-- 31. BlogPosts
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

-- 32. Galleries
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

-- 33. ContactMessages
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

-- 34. WebsiteSettings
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

-- 35. AuditLogs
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

-- 36. RefreshTokens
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

-- 37. Notifications
        CREATE TABLE dbo.Notifications
        (
            NotificationId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
            UserId INT NOT NULL,
            NotificationType NVARCHAR(50) NOT NULL,
            Title NVARCHAR(200) NOT NULL,
            Message NVARCHAR(1000) NOT NULL,
            RelatedEntityType NVARCHAR(50) NULL,
            RelatedEntityId BIGINT NULL,
            EventKey NVARCHAR(200) NULL,
            CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT SYSUTCDATETIME(),
            ReadAt DATETIME2(0) NULL,
            CONSTRAINT FK_Notifications_AppUsers FOREIGN KEY (UserId) REFERENCES dbo.AppUsers(UserId)
        );
