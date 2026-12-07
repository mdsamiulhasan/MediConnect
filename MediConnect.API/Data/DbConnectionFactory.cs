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

            // Require TLS and validate the SQL Server certificate. User Secrets
            // continues to supply the server and authentication settings, but a
            // TrustServerCertificate override must never disable validation.
            var options = new SqlConnectionStringBuilder(connectionString)
            {
                Encrypt = true,
                TrustServerCertificate = false
            };

            return new SqlConnection(options.ConnectionString);
        }
    }
}
