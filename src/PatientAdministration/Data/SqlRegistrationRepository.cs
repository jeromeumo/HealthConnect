using System.Data;
using Microsoft.Data.SqlClient;
using PatientAdministration.Models;

namespace PatientAdministration.Data;

public class SqlRegistrationRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public SqlRegistrationRepository(
        SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task SaveAsync(
        Patient patient,
        Hl7Message message,
        CancellationToken token = default)
    {
        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(token);

        await using var transaction =
            (SqlTransaction)await connection
                .BeginTransactionAsync(token);

        const string patientSql = """
            INSERT INTO dbo.Patients
            (
                PatientId,
                PatientNumber,
                FirstName,
                LastName,
                DateOfBirth,
                AdministrativeSex,
                RegisteredAt
            )
            VALUES
            (
                @PatientId,
                @PatientNumber,
                @FirstName,
                @LastName,
                @DateOfBirth,
                @AdministrativeSex,
                @RegisteredAt
            );
            """;

        using var patientCommand = new SqlCommand(
            patientSql, connection, transaction);

        patientCommand.Parameters.Add(
            "@PatientId", SqlDbType.UniqueIdentifier)
            .Value = patient.Id;

        patientCommand.Parameters.Add(
            "@PatientNumber", SqlDbType.NVarChar, 50)
            .Value = patient.PatientNumber;

        patientCommand.Parameters.Add(
            "@FirstName", SqlDbType.NVarChar, 100)
            .Value = patient.FirstName;

        patientCommand.Parameters.Add(
            "@LastName", SqlDbType.NVarChar, 100)
            .Value = patient.LastName;

        patientCommand.Parameters.Add(
            "@DateOfBirth", SqlDbType.Date)
            .Value = patient.DateOfBirth
                .ToDateTime(TimeOnly.MinValue);

        patientCommand.Parameters.Add(
            "@AdministrativeSex", SqlDbType.Char, 1)
            .Value = patient.AdministrativeSex;

        patientCommand.Parameters.Add(
            "@RegisteredAt", SqlDbType.DateTimeOffset)
            .Value = patient.RegisteredAt;

        await patientCommand.ExecuteNonQueryAsync(token);

        const string messageSql = """
            INSERT INTO dbo.IntegrationMessages
            (
                MessageControlId,
                PatientId,
                MessageType,
                Payload,
                Status,
                CreatedAt
            )
            VALUES
            (
                @MessageControlId,
                @PatientId,
                'ADT^A04',
                @Payload,
                'Pending',
                @CreatedAt
            );
            """;

        using var messageCommand = new SqlCommand(
            messageSql, connection, transaction);

        messageCommand.Parameters.Add(
            "@MessageControlId", SqlDbType.VarChar, 20)
            .Value = message.MessageControlId;

        messageCommand.Parameters.Add(
            "@PatientId", SqlDbType.UniqueIdentifier)
            .Value = patient.Id;

        messageCommand.Parameters.Add(
            "@Payload", SqlDbType.NVarChar, -1)
            .Value = message.Payload;

        messageCommand.Parameters.Add(
            "@CreatedAt", SqlDbType.DateTimeOffset)
            .Value = patient.RegisteredAt;

        await messageCommand.ExecuteNonQueryAsync(token);

        await transaction.CommitAsync(token);
    }

    public async Task<IReadOnlyList<Patient>> GetPatientsAsync(
        Guid? id,
        CancellationToken token = default)
    {
        var patients = new List<Patient>();

        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(token);

        const string sql = """
            SELECT
                PatientId,
                PatientNumber,
                FirstName,
                LastName,
                DateOfBirth,
                AdministrativeSex,
                RegisteredAt
            FROM dbo.Patients
            WHERE (@PatientId IS NULL OR PatientId = @PatientId)
            ORDER BY RegisteredAt DESC;
            """;

        using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@PatientId", SqlDbType.UniqueIdentifier)
            .Value = (object?)id ?? DBNull.Value;

        await using var reader =
            await command.ExecuteReaderAsync(token);

        while (await reader.ReadAsync(token))
        {
            patients.Add(new Patient
            {
                Id = reader.GetGuid(0),
                PatientNumber = reader.GetString(1),
                FirstName = reader.GetString(2),
                LastName = reader.GetString(3),
                DateOfBirth = DateOnly.FromDateTime(
                    reader.GetDateTime(4)),
                AdministrativeSex = reader.GetString(5),
                RegisteredAt =
                    reader.GetDateTimeOffset(6)
            });
        }

        return patients;
    }

    public async Task<Hl7Message?> GetHl7MessageAsync(
        Guid patientId,
        CancellationToken token = default)
    {
        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(token);

        const string sql = """
            SELECT TOP (1)
                MessageControlId,
                Payload
            FROM dbo.IntegrationMessages
            WHERE PatientId = @PatientId
              AND MessageType = 'ADT^A04'
            ORDER BY CreatedAt DESC, MessageControlId DESC;
            """;

        using var command = new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@PatientId", SqlDbType.UniqueIdentifier)
            .Value = patientId;

        await using var reader =
            await command.ExecuteReaderAsync(token);

        if (!await reader.ReadAsync(token))
        {
            return null;
        }

        return new Hl7Message(
            reader.GetString(0),
            reader.GetString(1));
    }
}