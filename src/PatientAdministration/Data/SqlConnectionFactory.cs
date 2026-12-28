using Microsoft.Data.SqlClient;

namespace PatientAdministration.Data;

public class SqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration
            .GetConnectionString("HealthConnect")
            ?? throw new InvalidOperationException(
                "HealthConnect connection string is missing.");
    }

    public SqlConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }
}