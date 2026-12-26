using MediConnect.API.Data;
using MediConnect.API.Models.Authentication;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Repositories.Authentication;

public class RegistrationRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public RegistrationRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<RegistrationResult> RegisterAsync(AppUser user)
    {
        using var connection = _connectionFactory.GetConnection();
        await connection.OpenAsync();

        using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();

        try
        {
            using (var checkUserNameCommand = new SqlCommand(
                "SELECT TOP 1 UserId FROM dbo.AppUsers WHERE NormalizedUserName = @NormalizedUserName",
                connection,
                transaction))
            {
                checkUserNameCommand.Parameters.AddWithValue("@NormalizedUserName", user.NormalizedUserName);

                var existingUserId = await checkUserNameCommand.ExecuteScalarAsync();
                if (existingUserId != null)
                {
                    await transaction.RollbackAsync();
                    return new RegistrationResult
                    {
                        Success = false,
                        IsDuplicate = true,
                        Message = "Username already exists."
                    };
                }
            }

            using (var checkEmailCommand = new SqlCommand(
                "SELECT TOP 1 UserId FROM dbo.AppUsers WHERE NormalizedEmail = @NormalizedEmail",
                connection,
                transaction))
            {
                checkEmailCommand.Parameters.AddWithValue("@NormalizedEmail", user.NormalizedEmail);

                var existingUserId = await checkEmailCommand.ExecuteScalarAsync();
                if (existingUserId != null)
                {
                    await transaction.RollbackAsync();
                    return new RegistrationResult
                    {
                        Success = false,
                        IsDuplicate = true,
                        Message = "Email already exists."
                    };
                }
            }

            int patientRoleId;
            using (var roleCommand = new SqlCommand(
                "SELECT TOP 1 RoleId FROM dbo.Roles WHERE NormalizedRoleName = N'PATIENT' AND IsActive = 1",
                connection,
                transaction))
            {
                var roleResult = await roleCommand.ExecuteScalarAsync();
                if (roleResult == null)
                {
                    await transaction.RollbackAsync();
                    return new RegistrationResult
                    {
                        Success = false,
                        Message = "Patient role is not available."
                    };
                }

                patientRoleId = Convert.ToInt32(roleResult);
            }

            int userId;
            using (var insertUserCommand = new SqlCommand(@"
INSERT INTO dbo.AppUsers
(
    FullName,
    UserName,
    NormalizedUserName,
    Email,
    NormalizedEmail,
    Phone,
    PasswordHash,
    SecurityStamp,
    IsEmailConfirmed,
    IsActive,
    IsDeleted,
    AccessFailedCount,
    LockoutEnd,
    LockoutEnabled,
    LastLoginAt,
    CreatedAt,
    CreatedBy,
    ModifiedAt,
    ModifiedBy
)
OUTPUT INSERTED.UserId
VALUES
(
    @FullName,
    @UserName,
    @NormalizedUserName,
    @Email,
    @NormalizedEmail,
    @Phone,
    @PasswordHash,
    @SecurityStamp,
    @IsEmailConfirmed,
    @IsActive,
    @IsDeleted,
    @AccessFailedCount,
    @LockoutEnd,
    @LockoutEnabled,
    @LastLoginAt,
    @CreatedAt,
    @CreatedBy,
    @ModifiedAt,
    @ModifiedBy
)", connection, transaction))
            {
                insertUserCommand.Parameters.AddWithValue("@FullName", user.FullName);
                insertUserCommand.Parameters.AddWithValue("@UserName", user.UserName);
                insertUserCommand.Parameters.AddWithValue("@NormalizedUserName", user.NormalizedUserName);
                insertUserCommand.Parameters.AddWithValue("@Email", user.Email);
                insertUserCommand.Parameters.AddWithValue("@NormalizedEmail", user.NormalizedEmail);
                insertUserCommand.Parameters.AddWithValue("@Phone", (object?)user.Phone ?? DBNull.Value);
                insertUserCommand.Parameters.AddWithValue("@PasswordHash", user.PasswordHash);
                insertUserCommand.Parameters.AddWithValue("@SecurityStamp", user.SecurityStamp);
                insertUserCommand.Parameters.AddWithValue("@IsEmailConfirmed", user.IsEmailConfirmed);
                insertUserCommand.Parameters.AddWithValue("@IsActive", user.IsActive);
                insertUserCommand.Parameters.AddWithValue("@IsDeleted", user.IsDeleted);
                insertUserCommand.Parameters.AddWithValue("@AccessFailedCount", user.AccessFailedCount);
                insertUserCommand.Parameters.AddWithValue("@LockoutEnd", (object?)user.LockoutEnd ?? DBNull.Value);
                insertUserCommand.Parameters.AddWithValue("@LockoutEnabled", user.LockoutEnabled);
                insertUserCommand.Parameters.AddWithValue("@LastLoginAt", (object?)user.LastLoginAt ?? DBNull.Value);
                insertUserCommand.Parameters.AddWithValue("@CreatedAt", user.CreatedAt);
                insertUserCommand.Parameters.AddWithValue("@CreatedBy", (object?)user.CreatedBy ?? DBNull.Value);
                insertUserCommand.Parameters.AddWithValue("@ModifiedAt", (object?)user.ModifiedAt ?? DBNull.Value);
                insertUserCommand.Parameters.AddWithValue("@ModifiedBy", (object?)user.ModifiedBy ?? DBNull.Value);

                var result = await insertUserCommand.ExecuteScalarAsync();
                userId = Convert.ToInt32(result);
                user.UserId = userId;
            }

            using (var insertRoleCommand = new SqlCommand(@"
INSERT INTO dbo.UserRoles
(
    UserId,
    RoleId,
    AssignedBy
)
VALUES
(
    @UserId,
    @RoleId,
    @AssignedBy
)", connection, transaction))
            {
                insertRoleCommand.Parameters.AddWithValue("@UserId", userId);
                insertRoleCommand.Parameters.AddWithValue("@RoleId", patientRoleId);
                insertRoleCommand.Parameters.AddWithValue("@AssignedBy", (object?)user.CreatedBy ?? DBNull.Value);

                await insertRoleCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();

            return new RegistrationResult
            {
                Success = true,
                UserId = userId,
                Message = "Registration completed successfully."
            };
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {
            await transaction.RollbackAsync();

            return new RegistrationResult
            {
                Success = false,
                IsDuplicate = true,
                Message = "Username or email already exists."
            };
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}