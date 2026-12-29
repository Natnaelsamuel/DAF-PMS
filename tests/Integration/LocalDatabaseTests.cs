using Microsoft.Data.SqlClient;

namespace DafPms.Integration;

public class LocalDatabaseTests
{
    [Fact]
    public async Task ConnectsToLocalSqlServerUsingWindowsAuthentication()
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

        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT DB_NAME()", connection);
        var database = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);

        Assert.Equal("dafpms", database);
    }
}
