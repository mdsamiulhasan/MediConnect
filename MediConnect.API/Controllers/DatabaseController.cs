using MediConnect.API.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DatabaseController : ControllerBase
    {
        private readonly DbConnectionFactory _connectionFactory;
        private readonly ILogger<DatabaseController> _logger;

        public DatabaseController(DbConnectionFactory connectionFactory, ILogger<DatabaseController> logger)
        {
            _connectionFactory = connectionFactory;
            _logger = logger;
        }

        [HttpGet("test-connection")]
        public IActionResult TestConnection()
        {
            try
            {
                using var connection = _connectionFactory.GetConnection();
                connection.Open();

                using var command = new SqlCommand("SELECT 1", connection);
                var result = command.ExecuteScalar();

                return Ok(new
                {
                    success = true,
                    message = "Database connection successful.",
                    database = connection.Database,
                    server = connection.DataSource,
                    result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Database connection test failed.");
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    success = false,
                    message = "Database connection failed.",
                    error = ex.Message
                });
            }
        }
    }
}