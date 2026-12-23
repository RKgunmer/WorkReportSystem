-- SQL Server 2025 Express / empty database only
-- v3 candidate: v2 plus recovered structural constraints. Exact v8 workbook unavailable for byte-for-byte comparison.
SET XACT_ABORT ON;
GO
CREATE TABLE [dbo].[Users] (
    [UserId] uniqueidentifier NOT NULL,
    [DisplayName] nvarchar(100) NOT NULL,
    [Email] nvarchar(256) NULL,
    [IsActive] bit NOT NULL CONSTRAINT [DF_Users_IsActive] DEFAULT (1),
    CONSTRAINT [PK_Users] PRIMARY KEY ([UserId])
);
GO
CREATE TABLE [dbo].[WorkTypeMaster] (
    [WorkTypeCode] varchar(20) NOT NULL,
    [WorkTypeName] nvarchar(50) NOT NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL CONSTRAINT [DF_WorkTypeMaster_IsActive] DEFAULT (1),
    CONSTRAINT [PK_WorkTypeMaster] PRIMARY KEY ([WorkTypeCode])
);
GO
CREATE TABLE [dbo].[PrefectureMaster] (
    [PrefectureCode] char(2) NOT NULL,
    [PrefectureName] nvarchar(10) NOT NULL,
    CONSTRAINT [PK_PrefectureMaster] PRIMARY KEY ([PrefectureCode])
);
GO
CREATE TABLE [dbo].[ReportSequences] (
    [SequenceKey] varchar(20) NOT NULL,
    [LastNumber] int NOT NULL,
    CONSTRAINT [PK_ReportSequences] PRIMARY KEY ([SequenceKey])
);
GO
CREATE TABLE [dbo].[WorkCases] (
    [CaseId] uniqueidentifier NOT NULL,
    [CaseNo] varchar(20) NULL,
    [CustomerName] nvarchar(200) NULL,
    [CustomerDepartment] nvarchar(100) NULL,
    [CustomerPosition] nvarchar(100) NULL,
    [CustomerContactName] nvarchar(100) NULL,
    [PostalCode] varchar(8) NULL,
    [PrefectureCode] char(2) NULL,
    [CityAddress] nvarchar(300) NULL,
    [PhoneNumber] varchar(30) NULL,
    [FaxNumber] varchar(30) NULL,
    [EmailAddress] nvarchar(254) NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [UpdatedBy] uniqueidentifier NOT NULL,
    [UpdatedAt] datetime2(3) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [Status] varchar(20) NOT NULL CONSTRAINT [DF_WorkCases_Status] DEFAULT ('Draft'),
    [IsDeleted] bit NOT NULL CONSTRAINT [DF_WorkCases_IsDeleted] DEFAULT (0),
    [DeletedAt] datetime2(3) NULL,
    [DeletedBy] uniqueidentifier NULL,
    CONSTRAINT [PK_WorkCases] PRIMARY KEY ([CaseId])
);
GO
CREATE TABLE [dbo].[Reports] (
    [ReportId] uniqueidentifier NOT NULL,
    [CaseId] uniqueidentifier NOT NULL,
    [ReportNo] varchar(20) NULL,
    [Status] varchar(20) NOT NULL CONSTRAINT [DF_Reports_Status] DEFAULT ('Draft'),
    [ReportVersion] int NOT NULL CONSTRAINT [DF_Reports_ReportVersion] DEFAULT (1),
    [WorkStartDate] date NULL,
    [WorkEndDate] date NULL,
    [MachineName] nvarchar(150) NULL,
    [SerialNumber] nvarchar(100) NULL,
    [ManufactureYearMonth] char(7) NULL,
    [ControlBoxType] varchar(30) NULL,
    [ControlBoxModel] nvarchar(100) NULL,
    [WorkConditions] nvarchar(max) NULL,
    [RequestDetails] nvarchar(max) NULL,
    [WorkDetails] nvarchar(max) NULL,
    [Symptom] nvarchar(max) NULL,
    [Cause] nvarchar(max) NULL,
    [ActionTaken] nvarchar(max) NULL,
    [FollowUp] nvarchar(max) NULL,
    [PrivateMemo] nvarchar(max) NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [UpdatedBy] uniqueidentifier NOT NULL,
    [CreatedAt] datetime2(3) NOT NULL,
    [UpdatedAt] datetime2(3) NOT NULL,
    [RegisteredAt] datetime2(3) NULL,
    [RowVersion] rowversion NOT NULL,
    [IsDeleted] bit NOT NULL CONSTRAINT [DF_Reports_IsDeleted] DEFAULT (0),
    [DeletedAt] datetime2(3) NULL,
    [DeletedBy] uniqueidentifier NULL,
    CONSTRAINT [PK_Reports] PRIMARY KEY ([ReportId])
);
GO
CREATE TABLE [dbo].[ReportWorkTypes] (
    [ReportId] uniqueidentifier NOT NULL,
    [WorkTypeCode] varchar(20) NOT NULL,
    [OtherText] nvarchar(100) NULL,
    CONSTRAINT [PK_ReportWorkTypes] PRIMARY KEY ([ReportId], [WorkTypeCode])
);
GO
CREATE TABLE [dbo].[AuditLogs] (
    [AuditId] bigint IDENTITY NOT NULL,
    [TargetType] varchar(20) NOT NULL,
    [TargetId] uniqueidentifier NOT NULL,
    [ActorUserId] uniqueidentifier NOT NULL,
    [Action] varchar(40) NOT NULL,
    [OccurredAt] datetime2(3) NOT NULL,
    [ReportVersion] int NULL,
    [DetailsJson] nvarchar(max) NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([AuditId])
);
GO
CREATE TABLE [dbo].[Photos] (
    [PhotoId] uniqueidentifier NOT NULL,
    [ReportId] uniqueidentifier NOT NULL,
    [SortOrder] tinyint NOT NULL,
    [OriginalStorageKey] nvarchar(500) NOT NULL,
    [EditedStorageKey] nvarchar(500) NULL,
    [AnnotationJson] nvarchar(max) NULL,
    [Comment] nvarchar(500) NULL,
    [UploadedAt] datetime2(3) NOT NULL,
    CONSTRAINT [PK_Photos] PRIMARY KEY ([PhotoId])
);
GO
CREATE TABLE [dbo].[KnowledgeExtractions] (
    [ExtractionId] uniqueidentifier NOT NULL,
    [ReportId] uniqueidentifier NULL,
    [SourceFileUrl] nvarchar(1000) NULL,
    [ExtractionMethod] varchar(20) NOT NULL,
    [ExtractionStatus] varchar(20) NOT NULL,
    [ExtractedCount] int NULL,
    [ModelName] nvarchar(100) NULL,
    [ErrorMessage] nvarchar(max) NULL,
    [StartedAtUtc] datetime2(3) NULL,
    [CompletedAtUtc] datetime2(3) NULL,
    CONSTRAINT [PK_KnowledgeExtractions] PRIMARY KEY ([ExtractionId])
);
GO
CREATE TABLE [dbo].[Knowledge] (
    [KnowledgeId] uniqueidentifier NOT NULL,
    [KnowledgeType] varchar(20) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [MachineModel] nvarchar(150) NULL,
    [Component] nvarchar(100) NULL,
    [Symptom] nvarchar(max) NULL,
    [Cause] nvarchar(max) NULL,
    [CauseStatus] varchar(20) NULL,
    [Diagnosis] nvarchar(max) NULL,
    [ActionTaken] nvarchar(max) NULL,
    [Result] nvarchar(max) NULL,
    [ResidualRisk] nvarchar(max) NULL,
    [TechnicalNote] nvarchar(max) NULL,
    [ReviewStatus] varchar(20) NOT NULL CONSTRAINT [DF_Knowledge_ReviewStatus] DEFAULT ('Candidate'),
    [CreationMethod] varchar(20) NOT NULL,
    [ExtractionId] uniqueidentifier NULL,
    [CreatedBy] uniqueidentifier NULL,
    [CreatedAtUtc] datetime2(3) NOT NULL,
    [UpdatedAtUtc] datetime2(3) NOT NULL,
    [ReviewedBy] uniqueidentifier NULL,
    [ReviewedAtUtc] datetime2(3) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Knowledge] PRIMARY KEY ([KnowledgeId])
);
GO
CREATE TABLE [dbo].[KnowledgeSources] (
    [KnowledgeSourceId] uniqueidentifier NOT NULL,
    [KnowledgeId] uniqueidentifier NOT NULL,
    [ReportId] uniqueidentifier NULL,
    [SourceFileUrl] nvarchar(1000) NULL,
    [SourceLocation] nvarchar(200) NULL,
    [SourceExcerpt] nvarchar(max) NULL,
    [CreatedAtUtc] datetime2(3) NOT NULL,
    CONSTRAINT [PK_KnowledgeSources] PRIMARY KEY ([KnowledgeSourceId])
);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [FK_WorkCases_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [FK_WorkCases_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [FK_WorkCases_DeletedBy] FOREIGN KEY ([DeletedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [FK_WorkCases_PrefectureCode] FOREIGN KEY ([PrefectureCode]) REFERENCES dbo.[PrefectureMaster]([PrefectureCode]);
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [FK_Reports_CaseId] FOREIGN KEY ([CaseId]) REFERENCES dbo.[WorkCases]([CaseId]);
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [FK_Reports_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [FK_Reports_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [FK_Reports_DeletedBy] FOREIGN KEY ([DeletedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[ReportWorkTypes] ADD CONSTRAINT [FK_ReportWorkTypes_ReportId] FOREIGN KEY ([ReportId]) REFERENCES dbo.[Reports]([ReportId]);
GO
ALTER TABLE dbo.[ReportWorkTypes] ADD CONSTRAINT [FK_ReportWorkTypes_WorkTypeCode] FOREIGN KEY ([WorkTypeCode]) REFERENCES dbo.[WorkTypeMaster]([WorkTypeCode]);
GO
ALTER TABLE dbo.[Photos] ADD CONSTRAINT [FK_Photos_ReportId] FOREIGN KEY ([ReportId]) REFERENCES dbo.[Reports]([ReportId]);
GO
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [FK_Knowledge_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[KnowledgeSources] ADD CONSTRAINT [FK_KnowledgeSources_KnowledgeId] FOREIGN KEY ([KnowledgeId]) REFERENCES dbo.[Knowledge]([KnowledgeId]);
GO
ALTER TABLE dbo.[KnowledgeSources] ADD CONSTRAINT [FK_KnowledgeSources_ReportId] FOREIGN KEY ([ReportId]) REFERENCES dbo.[Reports]([ReportId]);
GO
ALTER TABLE dbo.[KnowledgeExtractions] ADD CONSTRAINT [FK_KnowledgeExtractions_ReportId] FOREIGN KEY ([ReportId]) REFERENCES dbo.[Reports]([ReportId]);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [CK_WorkCases_Status] CHECK ([Status] IN ('Draft','Registered'));
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [CK_Reports_Status] CHECK ([Status] IN ('Draft','Registered','Voided'));
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [CK_WorkCases_SoftDelete] CHECK (([IsDeleted]=0 AND [DeletedAt] IS NULL AND [DeletedBy] IS NULL) OR ([IsDeleted]=1 AND [DeletedAt] IS NOT NULL AND [DeletedBy] IS NOT NULL));
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [CK_Reports_SoftDelete] CHECK (([IsDeleted]=0 AND [DeletedAt] IS NULL AND [DeletedBy] IS NULL) OR ([IsDeleted]=1 AND [DeletedAt] IS NOT NULL AND [DeletedBy] IS NOT NULL));
GO
CREATE UNIQUE INDEX [UX_WorkCases_CaseNo] ON dbo.[WorkCases]([CaseNo]) WHERE [CaseNo] IS NOT NULL;
GO
CREATE UNIQUE INDEX [UX_Reports_ReportNo] ON dbo.[Reports]([ReportNo]) WHERE [ReportNo] IS NOT NULL;
GO
-- Business required fields at registration and authorization are validated in ASP.NET Core.
-- Seed data is deliberately separate. No direct data edits in routine operations.

-- Recovered constraints and supporting indexes
ALTER TABLE dbo.[AuditLogs] ADD CONSTRAINT [FK_AuditLogs_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [FK_Knowledge_ExtractionId] FOREIGN KEY ([ExtractionId]) REFERENCES dbo.[KnowledgeExtractions]([ExtractionId]);
GO
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [FK_Knowledge_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES dbo.[Users]([UserId]);
GO
ALTER TABLE dbo.[WorkCases] ADD CONSTRAINT [CK_WorkCases_StatusCaseNo] CHECK (([Status]='Draft' AND [CaseNo] IS NULL) OR ([Status]='Registered' AND [CaseNo] IS NOT NULL));
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [CK_Reports_StatusReportNo] CHECK (([Status]='Draft' AND [ReportNo] IS NULL) OR ([Status] IN ('Registered','Voided') AND [ReportNo] IS NOT NULL));
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [CK_Reports_WorkPeriod] CHECK ([WorkStartDate] IS NULL OR [WorkEndDate] IS NULL OR [WorkStartDate]<=[WorkEndDate]);
GO
ALTER TABLE dbo.[Reports] ADD CONSTRAINT [CK_Reports_ReportVersion] CHECK ([ReportVersion]>=1);
GO
ALTER TABLE dbo.[Photos] ADD CONSTRAINT [CK_Photos_SortOrder] CHECK ([SortOrder] BETWEEN 1 AND 8);
GO
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [CK_Knowledge_KnowledgeType] CHECK ([KnowledgeType] IN ('Case','Insight'));
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [CK_Knowledge_CreationMethod] CHECK ([CreationMethod] IN ('AI','Manual'));
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [CK_Knowledge_ReviewStatus] CHECK ([ReviewStatus] IN ('Candidate','Reviewed','Returned'));
GO
ALTER TABLE dbo.[Knowledge] ADD CONSTRAINT [CK_Knowledge_CauseStatus] CHECK ([CauseStatus] IS NULL OR [CauseStatus] IN ('Confirmed','Suspected','Unknown'));
GO
ALTER TABLE dbo.[KnowledgeSources] ADD CONSTRAINT [CK_KnowledgeSources_Source] CHECK ([ReportId] IS NOT NULL OR NULLIF(LTRIM(RTRIM([SourceFileUrl])),N'') IS NOT NULL);
GO
ALTER TABLE dbo.[KnowledgeExtractions] ADD CONSTRAINT [CK_KnowledgeExtractions_Source] CHECK ([ReportId] IS NOT NULL OR NULLIF(LTRIM(RTRIM([SourceFileUrl])),N'') IS NOT NULL);
GO
ALTER TABLE dbo.[KnowledgeExtractions] ADD CONSTRAINT [CK_KnowledgeExtractions_ExtractionMethod] CHECK ([ExtractionMethod] IN ('AI','Manual'));
GO
ALTER TABLE dbo.[KnowledgeExtractions] ADD CONSTRAINT [CK_KnowledgeExtractions_ExtractionStatus] CHECK ([ExtractionStatus] IN ('Pending','Running','Completed','Failed'));
GO
ALTER TABLE dbo.[KnowledgeExtractions] ADD CONSTRAINT [CK_KnowledgeExtractions_ExtractedCount] CHECK ([ExtractedCount] IS NULL OR [ExtractedCount]>=0);
GO
CREATE UNIQUE INDEX [UX_Photos_ReportId_SortOrder] ON dbo.[Photos]([ReportId],[SortOrder]);
GO
CREATE INDEX [IX_Reports_CaseId] ON dbo.[Reports]([CaseId]);
GO
CREATE INDEX [IX_Reports_CreatedBy] ON dbo.[Reports]([CreatedBy]);
GO
CREATE INDEX [IX_WorkCases_CreatedBy] ON dbo.[WorkCases]([CreatedBy]);
GO
CREATE INDEX [IX_ReportWorkTypes_WorkTypeCode] ON dbo.[ReportWorkTypes]([WorkTypeCode]);
GO
CREATE INDEX [IX_AuditLogs_TargetType_TargetId] ON dbo.[AuditLogs]([TargetType],[TargetId]);
GO
CREATE INDEX [IX_KnowledgeSources_KnowledgeId] ON dbo.[KnowledgeSources]([KnowledgeId]);
GO
CREATE INDEX [IX_KnowledgeSources_ReportId] ON dbo.[KnowledgeSources]([ReportId]);
GO
CREATE INDEX [IX_Knowledge_ReviewStatus] ON dbo.[Knowledge]([ReviewStatus]);
GO
CREATE INDEX [IX_KnowledgeExtractions_ReportId] ON dbo.[KnowledgeExtractions]([ReportId]);
GO
