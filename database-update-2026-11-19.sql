-- JC Stream - recorded services of 8 and 15 November 2026
-- Run once on the live database after uploading the code and the MP3s.
-- Safe to run more than once: it only inserts rows that are missing.
-- The MP3 files themselves must be in App_Data/recordings/ with these names:
--   second-sunday-of-november-b0a1db66.mp3
--   family-weekend-1st-service-402475d8.mp3
--   family-weekend-2nd-service-cd695047.mp3

SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM Speakers WHERE Name = N'Pastor Dr. Morakinyo Oloyede')
    INSERT INTO Speakers (Name, Biography)
    VALUES (N'Pastor Dr. Morakinyo Oloyede',
            N'Pastor-in-Charge of Zone, RCCG Jesus Covenant, The Hall of Miracles, Bodija, Ibadan.');

DECLARE @speaker int =
    (SELECT TOP 1 Id FROM Speakers WHERE Name = N'Pastor Dr. Morakinyo Oloyede' ORDER BY Id);

-- 8 November 2026, first service, 8:00 WAT (07:00 UTC)
IF NOT EXISTS (SELECT 1 FROM Services
               WHERE Title = N'SECOND SUNDAY OF NOVEMBER'
                 AND StartsAtUtc = '2026-11-08T07:00:00')
    INSERT INTO Services (Title, StartsAtUtc, SpeakerId, IsPublished, IsLive, AudioOnly, AudioRecordingUrl)
    VALUES (N'SECOND SUNDAY OF NOVEMBER', '2026-11-08T07:00:00', @speaker, 1, 0, 0,
            N'/recordings/second-sunday-of-november-b0a1db66.mp3');

-- 15 November 2026, first service, 8:00 WAT (07:00 UTC)
IF NOT EXISTS (SELECT 1 FROM Services
               WHERE Title = N'Family weekend (1st service)'
                 AND StartsAtUtc = '2026-11-15T07:00:00')
    INSERT INTO Services (Title, StartsAtUtc, SpeakerId, IsPublished, IsLive, AudioOnly, AudioRecordingUrl)
    VALUES (N'Family weekend (1st service)', '2026-11-15T07:00:00', @speaker, 1, 0, 0,
            N'/recordings/family-weekend-1st-service-402475d8.mp3');

-- 15 November 2026, second service, 9:50 WAT (08:50 UTC)
IF NOT EXISTS (SELECT 1 FROM Services
               WHERE Title = N'Family weekend (2nd service)'
                 AND StartsAtUtc = '2026-11-15T08:50:00')
    INSERT INTO Services (Title, StartsAtUtc, SpeakerId, IsPublished, IsLive, AudioOnly, AudioRecordingUrl)
    VALUES (N'Family weekend (2nd service)', '2026-11-15T08:50:00', @speaker, 1, 0, 0,
            N'/recordings/family-weekend-2nd-service-cd695047.mp3');

-- What the live database now holds for these three dates
SELECT Id, Title, StartsAtUtc, IsPublished, AudioRecordingUrl
FROM Services
WHERE StartsAtUtc IN ('2026-11-08T07:00:00', '2026-11-15T07:00:00', '2026-11-15T08:50:00')
ORDER BY StartsAtUtc;
