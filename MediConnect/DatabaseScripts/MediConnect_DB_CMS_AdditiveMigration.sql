
SET XACT_ABORT ON;
BEGIN TRAN;

IF COL_LENGTH('dbo.DoctorProfiles', 'IsPublic') IS NULL
    ALTER TABLE dbo.DoctorProfiles ADD IsPublic BIT NOT NULL CONSTRAINT DF_DoctorProfiles_IsPublic DEFAULT 1;
IF COL_LENGTH('dbo.DoctorProfiles', 'ShortIntroduction') IS NULL
    ALTER TABLE dbo.DoctorProfiles ADD ShortIntroduction NVARCHAR(600) NULL;
IF COL_LENGTH('dbo.DoctorProfiles', 'YearsOfExperience') IS NULL
    ALTER TABLE dbo.DoctorProfiles ADD YearsOfExperience INT NULL;
IF COL_LENGTH('dbo.DoctorProfiles', 'AboutImagePath') IS NULL
    ALTER TABLE dbo.DoctorProfiles ADD AboutImagePath NVARCHAR(500) NULL;

IF COL_LENGTH('dbo.DoctorQualifications', 'ResultGrade') IS NULL
    ALTER TABLE dbo.DoctorQualifications ADD ResultGrade NVARCHAR(100) NULL;
IF COL_LENGTH('dbo.DoctorQualifications', 'CertificateImagePath') IS NULL
    ALTER TABLE dbo.DoctorQualifications ADD CertificateImagePath NVARCHAR(500) NULL;

IF COL_LENGTH('dbo.DoctorExperiences', 'Department') IS NULL
    ALTER TABLE dbo.DoctorExperiences ADD Department NVARCHAR(200) NULL;

IF COL_LENGTH('dbo.DoctorSpecializations', 'Icon') IS NULL
    ALTER TABLE dbo.DoctorSpecializations ADD Icon NVARCHAR(100) NULL;
IF COL_LENGTH('dbo.DoctorSpecializations', 'ImagePath') IS NULL
    ALTER TABLE dbo.DoctorSpecializations ADD ImagePath NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.DoctorSpecializations', 'SortOrder') IS NULL
    ALTER TABLE dbo.DoctorSpecializations ADD SortOrder INT NOT NULL CONSTRAINT DF_DoctorSpecializations_SortOrder DEFAULT 0;
IF COL_LENGTH('dbo.DoctorSpecializations', 'IsActive') IS NULL
    ALTER TABLE dbo.DoctorSpecializations ADD IsActive BIT NOT NULL CONSTRAINT DF_DoctorSpecializations_IsActive DEFAULT 1;

IF COL_LENGTH('dbo.DoctorServices', 'Icon') IS NULL
    ALTER TABLE dbo.DoctorServices ADD Icon NVARCHAR(100) NULL;
IF COL_LENGTH('dbo.DoctorServices', 'ServicePrice') IS NULL
    ALTER TABLE dbo.DoctorServices ADD ServicePrice DECIMAL(18,2) NULL;

IF COL_LENGTH('dbo.DoctorChambers', 'VisitingDays') IS NULL
    ALTER TABLE dbo.DoctorChambers ADD VisitingDays NVARCHAR(200) NULL;
IF COL_LENGTH('dbo.DoctorChambers', 'VisitingTime') IS NULL
    ALTER TABLE dbo.DoctorChambers ADD VisitingTime NVARCHAR(200) NULL;
IF COL_LENGTH('dbo.DoctorChambers', 'ChamberImagePath') IS NULL
    ALTER TABLE dbo.DoctorChambers ADD ChamberImagePath NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.DoctorChambers', 'AppointmentAvailability') IS NULL
    ALTER TABLE dbo.DoctorChambers ADD AppointmentAvailability BIT NOT NULL CONSTRAINT DF_DoctorChambers_ApptAvail DEFAULT 1;

IF COL_LENGTH('dbo.BlogPosts', 'CategoryName') IS NULL
    ALTER TABLE dbo.BlogPosts ADD CategoryName NVARCHAR(150) NULL;
IF COL_LENGTH('dbo.BlogPosts', 'AuthorName') IS NULL
    ALTER TABLE dbo.BlogPosts ADD AuthorName NVARCHAR(150) NULL;
IF COL_LENGTH('dbo.BlogPosts', 'SeoTitle') IS NULL
    ALTER TABLE dbo.BlogPosts ADD SeoTitle NVARCHAR(250) NULL;
IF COL_LENGTH('dbo.BlogPosts', 'SeoDescription') IS NULL
    ALTER TABLE dbo.BlogPosts ADD SeoDescription NVARCHAR(500) NULL;

IF COL_LENGTH('dbo.Galleries', 'Category') IS NULL
    ALTER TABLE dbo.Galleries ADD Category NVARCHAR(150) NULL;

IF OBJECT_ID('dbo.BlogCategories', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.BlogCategories (
        BlogCategoryId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_BlogCategories PRIMARY KEY,
        CategoryName NVARCHAR(150) NOT NULL,
        Slug NVARCHAR(170) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_BlogCategories_IsActive DEFAULT 1,
        SortOrder INT NOT NULL CONSTRAINT DF_BlogCategories_SortOrder DEFAULT 0,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_BlogCategories_CreatedAt DEFAULT SYSUTCDATETIME()
    );
END
IF COL_LENGTH('dbo.BlogPosts', 'BlogCategoryId') IS NULL
BEGIN
    ALTER TABLE dbo.BlogPosts ADD BlogCategoryId INT NULL;
    ALTER TABLE dbo.BlogPosts ADD CONSTRAINT FK_BlogPosts_BlogCategories FOREIGN KEY (BlogCategoryId) REFERENCES dbo.BlogCategories(BlogCategoryId);
END

IF OBJECT_ID('dbo.PatientReviews', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PatientReviews (
        PatientReviewId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PatientReviews PRIMARY KEY,
        DoctorId INT NOT NULL,
        PatientName NVARCHAR(150) NOT NULL,
        PatientPhotoPath NVARCHAR(500) NULL,
        Rating TINYINT NOT NULL,
        ReviewDescription NVARCHAR(2000) NOT NULL,
        ReviewDate DATE NOT NULL CONSTRAINT DF_PatientReviews_ReviewDate DEFAULT CAST(SYSUTCDATETIME() AS DATE),
        IsApproved BIT NOT NULL CONSTRAINT DF_PatientReviews_IsApproved DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_PatientReviews_IsActive DEFAULT 1,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_PatientReviews_CreatedAt DEFAULT SYSUTCDATETIME(),
        ModifiedAt DATETIME2(0) NULL,
        CONSTRAINT FK_PatientReviews_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT CK_PatientReviews_Rating CHECK (Rating BETWEEN 1 AND 5)
    );
    CREATE INDEX IX_PatientReviews_Doctor_Approved ON dbo.PatientReviews(DoctorId, IsApproved, IsActive, ReviewDate DESC);
END

IF OBJECT_ID('dbo.HomePageSections', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.HomePageSections (
        HomePageSectionId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HomePageSections PRIMARY KEY,
        SectionKey NVARCHAR(80) NOT NULL,
        SectionTitle NVARCHAR(200) NULL,
        SectionSubtitle NVARCHAR(300) NULL,
        SectionDescription NVARCHAR(2000) NULL,
        BackgroundImagePath NVARCHAR(500) NULL,
        DisplayOrder INT NOT NULL CONSTRAINT DF_HomePageSections_DisplayOrder DEFAULT 0,
        IsEnabled BIT NOT NULL CONSTRAINT DF_HomePageSections_IsEnabled DEFAULT 1,
        UpdatedAt DATETIME2(0) NULL,
        UpdatedBy INT NULL,
        CONSTRAINT UQ_HomePageSections_SectionKey UNIQUE (SectionKey),
        CONSTRAINT FK_HomePageSections_UpdatedBy FOREIGN KEY (UpdatedBy) REFERENCES dbo.AppUsers(UserId)
    );
END

IF OBJECT_ID('dbo.AppointmentRequests', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppointmentRequests (
        AppointmentRequestId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppointmentRequests PRIMARY KEY,
        DoctorId INT NULL,
        ChamberId INT NULL,
        PatientName NVARCHAR(150) NOT NULL,
        PhoneNumber NVARCHAR(25) NOT NULL,
        EmailAddress NVARCHAR(256) NULL,
        AppointmentDate DATE NULL,
        PreferredTime NVARCHAR(50) NULL,
        Problem NVARCHAR(1500) NULL,
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_AppointmentRequests_Status DEFAULT 'Pending',
        AdminNotes NVARCHAR(1000) NULL,
        AppointmentId BIGINT NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppointmentRequests_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt DATETIME2(0) NULL,
        CONSTRAINT FK_AppointmentRequests_DoctorProfiles FOREIGN KEY (DoctorId) REFERENCES dbo.DoctorProfiles(DoctorId),
        CONSTRAINT FK_AppointmentRequests_DoctorChambers FOREIGN KEY (ChamberId) REFERENCES dbo.DoctorChambers(ChamberId)
    );
    CREATE INDEX IX_AppointmentRequests_Status_Date ON dbo.AppointmentRequests(Status, AppointmentDate DESC, CreatedAt DESC);
END
IF COL_LENGTH('dbo.AppointmentRequests', 'AppointmentId') IS NULL
    ALTER TABLE dbo.AppointmentRequests ADD AppointmentId BIGINT NULL;
IF COL_LENGTH('dbo.AppointmentRequests', 'AppointmentId') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_AppointmentRequests_Appointments' AND parent_object_id = OBJECT_ID('dbo.AppointmentRequests'))
   AND OBJECT_ID('dbo.Appointments', 'U') IS NOT NULL
    ALTER TABLE dbo.AppointmentRequests ADD CONSTRAINT FK_AppointmentRequests_Appointments FOREIGN KEY (AppointmentId) REFERENCES dbo.Appointments(AppointmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_AppointmentRequests_AppointmentId' AND object_id = OBJECT_ID('dbo.AppointmentRequests'))
   AND COL_LENGTH('dbo.AppointmentRequests', 'AppointmentId') IS NOT NULL
    EXEC('CREATE UNIQUE INDEX UX_AppointmentRequests_AppointmentId ON dbo.AppointmentRequests(AppointmentId) WHERE AppointmentId IS NOT NULL');
COMMIT;
PRINT 'MediConnect CMS additive migration applied.';
