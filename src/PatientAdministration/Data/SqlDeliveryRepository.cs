using System.Data;
using Microsoft.Data.SqlClient;

namespace PatientAdministration.Data;

public class SqlDeliveryRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public SqlDeliveryRepository(
        SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<long?> BeginAsync(
        string messageControlId,
        CancellationToken token = default)
    {
        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(token);

        using var command = new SqlCommand(
            "dbo.BeginMessageDelivery", connection);

        command.CommandType = CommandType.StoredProcedure;

        command.Parameters.Add(
            "@MessageControlId", SqlDbType.VarChar, 20)
            .Value = messageControlId;

        var result = await command.ExecuteScalarAsync(token);

        return result is long attemptId
            ? attemptId
            : null;
    }

    public async Task CompleteAsync(
        string messageControlId,
        long attemptId,
        string status,
        string? ackCode,
        string? ackPayload,
        string? errorSummary,
        CancellationToken token = default)
    {
        await using var connection =
            _connectionFactory.CreateConnection();

        await connection.OpenAsync(token);

        using var command = new SqlCommand(
            "dbo.CompleteMessageDelivery", connection);

        command.CommandType = CommandType.StoredProcedure;

        command.Parameters.Add(
            "@MessageControlId", SqlDbType.VarChar, 20)
            .Value = messageControlId;

        command.Parameters.Add(
            "@AttemptId", SqlDbType.BigInt)
            .Value = attemptId;

        command.Parameters.Add(
            "@Status", SqlDbType.VarChar, 30)
            .Value = status;

        command.Parameters.Add(
            "@AckCode", SqlDbType.Char, 2)
            .Value = (object?)ackCode ?? DBNull.Value;

        command.Parameters.Add(
            "@AckPayload", SqlDbType.NVarChar, -1)
            .Value = (object?)ackPayload ?? DBNull.Value;

        command.Parameters.Add(
            "@ErrorSummary", SqlDbType.NVarChar, 500)
            .Value = (object?)errorSummary ?? DBNull.Value;

        await command.ExecuteNonQueryAsync(token);
    }
}