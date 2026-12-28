USE [HealthConnect];
GO

CREATE OR ALTER PROCEDURE dbo.BeginMessageDelivery
    @MessageControlId VARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Now DATETIMEOFFSET(3) =
        TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');

    DECLARE @AttemptNumber INT;
    DECLARE @AttemptId BIGINT;

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.IntegrationMessages
        SET
            Status = 'Sending',
            LastAttemptAt = @Now
        WHERE MessageControlId = @MessageControlId
          AND Status IN ('Pending', 'TransportFailed');

        IF @@ROWCOUNT = 0
        BEGIN
            COMMIT TRANSACTION;

            SELECT CAST(NULL AS BIGINT) AS AttemptId;
            RETURN;
        END;

        SELECT @AttemptNumber =
            ISNULL(MAX(AttemptNumber), 0) + 1
        FROM dbo.MessageDeliveryAttempts
        WHERE MessageControlId = @MessageControlId;

        INSERT INTO dbo.MessageDeliveryAttempts
        (
            MessageControlId,
            AttemptNumber,
            Status,
            StartedAt
        )
        VALUES
        (
            @MessageControlId,
            @AttemptNumber,
            'Started',
            @Now
        );

        SET @AttemptId = CONVERT(BIGINT, SCOPE_IDENTITY());

        COMMIT TRANSACTION;

        SELECT @AttemptId AS AttemptId;

    END TRY
    BEGIN CATCH

        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        THROW;

    END CATCH;
END;
GO


CREATE OR ALTER PROCEDURE dbo.CompleteMessageDelivery
    @MessageControlId VARCHAR(20),
    @AttemptId BIGINT,
    @Status VARCHAR(30),
    @AckCode CHAR(2) = NULL,
    @AckPayload NVARCHAR(MAX) = NULL,
    @ErrorSummary NVARCHAR(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Status IS NULL OR @Status NOT IN
    (
        'Accepted',
        'ApplicationError',
        'Rejected',
        'TransportFailed',
        'Uncertain'
    )
    BEGIN
        THROW 50003, 'Invalid delivery status.', 1;
    END;

    DECLARE @Now DATETIMEOFFSET(3) =
        TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.IntegrationMessages
        SET Status = @Status
        WHERE MessageControlId = @MessageControlId
          AND Status = 'Sending'
          AND EXISTS
          (
              SELECT 1
              FROM dbo.MessageDeliveryAttempts
              WHERE AttemptId = @AttemptId
                AND MessageControlId = @MessageControlId
                AND Status = 'Started'
          );

        IF @@ROWCOUNT <> 1
            THROW 50001, 'Invalid message delivery state.', 1;

        UPDATE dbo.MessageDeliveryAttempts
        SET
            Status = @Status,
            AckCode = @AckCode,
            AckPayload = @AckPayload,
            ErrorSummary = @ErrorSummary,
            CompletedAt = @Now
        WHERE AttemptId = @AttemptId
          AND MessageControlId = @MessageControlId
          AND Status = 'Started';

        IF @@ROWCOUNT <> 1
            THROW 50002, 'Invalid delivery attempt.', 1;

        COMMIT TRANSACTION;

    END TRY
    BEGIN CATCH

        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        THROW;

    END CATCH;
END;
GO

-- Verify successful deployment

SELECT
    @@SERVERNAME AS ServerName,
    DB_NAME() AS DatabaseName;

SELECT
    SCHEMA_NAME(schema_id) AS SchemaName,
    name AS ProcedureName,
    create_date,
    modify_date
FROM sys.procedures
WHERE name IN
(
    'BeginMessageDelivery',
    'CompleteMessageDelivery'
);
GO
