BEGIN TRANSACTION;
ALTER TABLE [Services] ADD [ThumbnailUrl] nvarchar(2048) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261008093030_AddServiceThumbnail', N'10.0.12');

COMMIT;
GO

