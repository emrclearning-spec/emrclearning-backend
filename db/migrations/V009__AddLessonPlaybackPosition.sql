-- V009: Persist per-user video playback position (in seconds) across sign-outs and devices
IF COL_LENGTH('dbo.EnrollmentLessonProgress', 'LastPositionSeconds') IS NULL
BEGIN
    ALTER TABLE dbo.EnrollmentLessonProgress
    ADD LastPositionSeconds INT NOT NULL
        CONSTRAINT DF_EnrollmentLessonProgress_LastPositionSeconds DEFAULT 0;
END
GO
