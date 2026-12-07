using MediConnect.API.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MediConnect.API.Tests;

public sealed class DbConnectionFactoryTests
{
    [Fact]
    public void GetConnectionRequiresEncryptionAndCertificateValidation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=localhost;Database=MediConnect_DB;Integrated Security=True;Encrypt=False;TrustServerCertificate=True"
            })
            .Build();

        using var connection = new DbConnectionFactory(configuration).GetConnection();
        var options = new SqlConnectionStringBuilder(connection.ConnectionString);

        Assert.True(options.Encrypt);
        Assert.False(options.TrustServerCertificate);
        Assert.Equal("MediConnect_DB", options.InitialCatalog);
    }
}
