using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Dashboard;
using MediConnect.API.ViewModels.Dashboard;
using Microsoft.Data.SqlClient;

namespace MediConnect.API.Services.Dashboard;

public sealed class DashboardService
{
    private readonly DashboardRepository _dashboardRepository;
    private readonly UserRoleRepository _userRoleRepository;
    private readonly RoleMenuPermissionRepository _roleMenuPermissionRepository;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(
        DashboardRepository dashboardRepository,
        UserRoleRepository userRoleRepository,
        RoleMenuPermissionRepository roleMenuPermissionRepository,
        ILogger<DashboardService> logger)
    {
        _dashboardRepository = dashboardRepository;
        _userRoleRepository = userRoleRepository;
        _roleMenuPermissionRepository = roleMenuPermissionRepository;
        _logger = logger;
    }

    public async Task<DashboardOverviewVM> GetOverviewAsync(int callerUserId, DateOnly fromDate, DateOnly toDate)
    {
        await EnsureAuthorizedAsync(callerUserId);

        try
        {
            return await _dashboardRepository.GetOverviewAsync(fromDate, toDate);
        }
        catch (SqlException exception)
        {
            _logger.LogError(exception, "Dashboard overview query failed for authorized user {UserId}.", callerUserId);
            throw;
        }
    }

    public async Task EnsureAuthorizedAsync(int callerUserId)
    {
        if (callerUserId <= 0 || !await _roleMenuPermissionRepository.IsUserActiveAsync(callerUserId))
            throw new UnauthorizedAccessException();
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!roles.Any(role => role.IsActive && string.Equals(role.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase)))
            throw new UnauthorizedAccessException();
    }
}
