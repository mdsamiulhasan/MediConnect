/* Phase 13 notification storage proposal. Review and approve before execution.
   This file has never been executed and creates no records. */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
    BEGIN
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
    END;

    IF COL_LENGTH(N'dbo.Notifications', N'NotificationId') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'UserId') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'NotificationType') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'Title') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'Message') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'RelatedEntityType') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'RelatedEntityId') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'EventKey') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'CreatedAt') IS NULL
       OR COL_LENGTH(N'dbo.Notifications', N'ReadAt') IS NULL
    BEGIN
        ;THROW 51000, 'dbo.Notifications exists but does not match the reviewed Phase 13 schema. No migration was applied.', 1;
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys fk
        JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=fk.object_id
        WHERE fk.parent_object_id=OBJECT_ID(N'dbo.Notifications')
          AND fk.referenced_object_id=OBJECT_ID(N'dbo.AppUsers')
          AND fkc.parent_column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.Notifications'),N'UserId',N'ColumnId')
          AND fkc.referenced_column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.AppUsers'),N'UserId',N'ColumnId')
    )
    BEGIN
        ALTER TABLE dbo.Notifications WITH CHECK
            ADD CONSTRAINT FK_Notifications_AppUsers FOREIGN KEY(UserId) REFERENCES dbo.AppUsers(UserId);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Notifications') AND name=N'IX_Notifications_User_Created')
        CREATE INDEX IX_Notifications_User_Created ON dbo.Notifications(UserId, CreatedAt DESC, NotificationId DESC) INCLUDE(ReadAt);

    IF EXISTS
    (
        SELECT 1 FROM sys.indexes i
        WHERE i.object_id=OBJECT_ID(N'dbo.Notifications') AND i.name=N'UX_Notifications_EventKey'
          AND (i.is_unique=0 OR i.has_filter=0 OR UPPER(COALESCE(i.filter_definition,N'')) NOT LIKE N'%EVENTKEY%IS NOT NULL%'
               OR NOT EXISTS (SELECT 1 FROM sys.index_columns ic
                              WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id
                                AND ic.key_ordinal=1 AND ic.column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.Notifications'),N'EventKey',N'ColumnId')))
    )
    BEGIN
        ;THROW 51002, 'The existing UX_Notifications_EventKey index is not the reviewed unique EventKey index.', 1;
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Notifications') AND name=N'UX_Notifications_EventKey')
    BEGIN
        IF EXISTS (SELECT EventKey FROM dbo.Notifications WHERE EventKey IS NOT NULL GROUP BY EventKey HAVING COUNT_BIG(*) > 1)
        BEGIN
            ;THROW 51001, 'Duplicate notification event keys exist; resolve them before adding the unique index.', 1;
        END;
        CREATE UNIQUE INDEX UX_Notifications_EventKey ON dbo.Notifications(EventKey) WHERE EventKey IS NOT NULL;
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    ;THROW;
END CATCH;
