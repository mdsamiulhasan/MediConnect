using Microsoft.Data.SqlClient;

namespace MediConnect.API.Data
{
    public class DbConnectionFactory
    {
        private readonly IConfiguration _configuration;

        public DbConnectionFactory(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public SqlConnection GetConnection()
        {
            string? connectionString =
                _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
            }

            // Always require TLS. TrustServerCertificate is respected from the
            // connection string so dev environments can use self-signed SQL certs.
            var options = new SqlConnectionStringBuilder(connectionString)
            {
                Encrypt = true
            };

            return new SqlConnection(options.ConnectionString);
        }
    }
}
