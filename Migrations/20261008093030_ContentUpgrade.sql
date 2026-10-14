BEGIN TRANSACTION;
ALTER TABLE [Services] ADD [ThumbnailUrl] nvarchar(2048) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261008093030_AddServiceThumbnail', N'10.0.12');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [GivingAccounts] (
    [Id] int NOT NULL IDENTITY,
    [AccountName] nvarchar(150) NOT NULL,
    [BankName] nvarchar(100) NOT NULL,
    [AccountNumber] nvarchar(10) NOT NULL,
    [PaymentUrl] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL,
    [DisplayOrder] int NOT NULL,
    CONSTRAINT [PK_GivingAccounts] PRIMARY KEY ([Id])
);

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AccountName', N'AccountNumber', N'BankName', N'DisplayOrder', N'IsActive', N'PaymentUrl') AND [object_id] = OBJECT_ID(N'[GivingAccounts]'))
    SET IDENTITY_INSERT [GivingAccounts] ON;
INSERT INTO [GivingAccounts] ([Id], [AccountName], [AccountNumber], [BankName], [DisplayOrder], [IsActive], [PaymentUrl])
VALUES (1, N'R. C .C. G JESUS COVENANT', N'0029414689', N'Guaranty Trust Bank', 0, CAST(1 AS bit), NULL);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AccountName', N'AccountNumber', N'BankName', N'DisplayOrder', N'IsActive', N'PaymentUrl') AND [object_id] = OBJECT_ID(N'[GivingAccounts]'))
    SET IDENTITY_INSERT [GivingAccounts] OFF;

CREATE INDEX [IX_GivingAccounts_IsActive_DisplayOrder] ON [GivingAccounts] ([IsActive], [DisplayOrder]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261008094259_AddGivingAccounts', N'10.0.12');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [VisitorRequests] (
    [Id] nvarchar(32) NOT NULL,
    [Name] nvarchar(80) NOT NULL,
    [Phone] nvarchar(20) NOT NULL,
    [Email] nvarchar(120) NULL,
    [Message] nvarchar(1000) NULL,
    [IsFirstTime] bit NOT NULL,
    [GaveLifeToChrist] bit NOT NULL,
    [WantsToJoin] bit NOT NULL,
    [HasPrayerRequest] bit NOT NULL,
    [WantsCounselling] bit NOT NULL,
    [NeedsWelfareSupport] bit NOT NULL,
    [WantsMembershipInformation] bit NOT NULL,
    [Status] int NOT NULL,
    [CreatedUtc] datetime2 NOT NULL,
    CONSTRAINT [PK_VisitorRequests] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_VisitorRequests_Status_CreatedUtc] ON [VisitorRequests] ([Status], [CreatedUtc]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261008094915_AddVisitorRequests', N'10.0.12');

COMMIT;
GO

