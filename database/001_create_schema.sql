IF DB_ID(N'HealthConnect') IS NULL
BEGIN
    EXEC(N'CREATE DATABASE HealthConnect');
END;
GO

USE HealthConnect;
GO

-- Patient records

IF OBJECT_ID(N'dbo.Patients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Patients
    (
        PatientId UNIQUEIDENTIFIER PRIMARY KEY,
        PatientNumber NVARCHAR(50) NOT NULL UNIQUE,
        FirstName NVARCHAR(100) NOT NULL,
        LastName NVARCHAR(100) NOT NULL,
        DateOfBirth DATE NOT NULL,
        AdministrativeSex CHAR(1) NOT NULL,
        RegisteredAt DATETIMEOFFSET(3) NOT NULL,

        CONSTRAINT CK_Patients_AdministrativeSex
        CHECK (AdministrativeSex IN ('M', 'F', 'O', 'U'))
    );
END;
GO

-- HL7 messages

IF OBJECT_ID(N'dbo.IntegrationMessages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IntegrationMessages
    (
        MessageControlId VARCHAR(20) PRIMARY KEY,
        PatientId UNIQUEIDENTIFIER NOT NULL,
        MessageType VARCHAR(30) NOT NULL,
        Payload NVARCHAR(MAX) NOT NULL,
        Status VARCHAR(30) NOT NULL DEFAULT 'Pending',
        CreatedAt DATETIMEOFFSET(3) NOT NULL,
        LastAttemptAt DATETIMEOFFSET(3) NULL,

        CONSTRAINT FK_Messages_Patients
        FOREIGN KEY (PatientId)
        REFERENCES dbo.Patients(PatientId),

        CONSTRAINT CK_Messages_Status
        CHECK (Status IN (
            'Pending',
            'Sending',
            'Accepted',
            'ApplicationError',
            'Rejected',
            'TransportFailed',
            'Uncertain'
        ))
    );

    CREATE INDEX IX_IntegrationMessages_Status
    ON dbo.IntegrationMessages(Status, CreatedAt);

    CREATE INDEX IX_IntegrationMessages_PatientId
    ON dbo.IntegrationMessages(PatientId);
END;
GO

-- Message delivery history

IF OBJECT_ID(N'dbo.MessageDeliveryAttempts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MessageDeliveryAttempts
    (
        AttemptId BIGINT IDENTITY(1,1) PRIMARY KEY,
        MessageControlId VARCHAR(20) NOT NULL,
        AttemptNumber INT NOT NULL,
        Status VARCHAR(30) NOT NULL,
        AckCode CHAR(2) NULL,
        AckPayload NVARCHAR(MAX) NULL,
        ErrorSummary NVARCHAR(500) NULL,
        StartedAt DATETIMEOFFSET(3) NOT NULL,
        CompletedAt DATETIMEOFFSET(3) NULL,

        CONSTRAINT FK_Attempts_Messages
        FOREIGN KEY (MessageControlId)
        REFERENCES dbo.IntegrationMessages(MessageControlId),

        CONSTRAINT UQ_MessageAttempt
        UNIQUE (MessageControlId, AttemptNumber),

        CONSTRAINT CK_Attempts_AckCode
        CHECK (AckCode IN ('AA', 'AE', 'AR')),

        CONSTRAINT CK_Attempts_Status
        CHECK (Status IN (
            'Started',
            'Accepted',
            'ApplicationError',
            'Rejected',
            'TransportFailed',
            'Uncertain'
        )),

        CONSTRAINT CK_Attempts_Number
        CHECK (AttemptNumber > 0)
    );
END;
GO