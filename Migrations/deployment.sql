IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE TABLE [Series] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(160) NOT NULL,
        [Description] nvarchar(2000) NULL,
        CONSTRAINT [PK_Series] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE TABLE [Speakers] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(120) NOT NULL,
        [Biography] nvarchar(2000) NULL,
        CONSTRAINT [PK_Speakers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE TABLE [Services] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(160) NOT NULL,
        [Description] nvarchar(4000) NULL,
        [Scripture] nvarchar(200) NULL,
        [StartsAtUtc] datetime2 NOT NULL,
        [SpeakerId] int NULL,
        [SeriesId] int NULL,
        [IsPublished] bit NOT NULL,
        [IsLive] bit NOT NULL,
        [LiveVideoUrl] nvarchar(2048) NULL,
        [LiveAudioUrl] nvarchar(2048) NULL,
        [VideoRecordingUrl] nvarchar(2048) NULL,
        [AudioRecordingUrl] nvarchar(2048) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Services_Series_SeriesId] FOREIGN KEY ([SeriesId]) REFERENCES [Series] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Services_Speakers_SpeakerId] FOREIGN KEY ([SpeakerId]) REFERENCES [Speakers] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Services_IsLive] ON [Services] ([IsLive]) WHERE [IsLive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Services_IsPublished_StartsAtUtc] ON [Services] ([IsPublished], [StartsAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Services_SeriesId] ON [Services] ([SeriesId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Services_SpeakerId] ON [Services] ([SpeakerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260928211947_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260928211947_InitialCreate', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006083940_AudioServicesAndMessageDrafts'
)
BEGIN
    ALTER TABLE [Services] ADD [AudioOnly] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006083940_AudioServicesAndMessageDrafts'
)
BEGIN
    ALTER TABLE [Services] ADD [MessageDraft] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006083940_AudioServicesAndMessageDrafts'
)
BEGIN
    ALTER TABLE [Services] ADD [Transcript] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006083940_AudioServicesAndMessageDrafts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006083940_AudioServicesAndMessageDrafts', N'10.0.12');
END;

COMMIT;
GO

