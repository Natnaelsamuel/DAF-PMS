using Microsoft.Data.SqlClient;

namespace DafPms.Integration;

public class LocalDatabaseTests
{
    internal static SqlConnection CreateConnection()
    {
        var settings = new SqlConnectionStringBuilder
        {
            DataSource = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
                ? @"(localdb)\MSSQLLocalDB"
                : "localhost",
            InitialCatalog = "dafpms",
            IntegratedSecurity = true,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = true, // Only for this local SQL Server connection.
            ConnectTimeout = 5
        };

        return new SqlConnection(settings.ConnectionString);
    }

    [Fact]
    public async Task ConnectsToLocalSqlServerUsingWindowsAuthentication()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT DB_NAME()", connection);
        var database = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);

        Assert.Equal("dafpms", database);
    }
}
