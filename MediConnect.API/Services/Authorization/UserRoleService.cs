using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.ViewModels.Authorization;

namespace MediConnect.API.Services.Authorization;

public class UserRoleService
{
    private readonly UserRoleRepository _userRoleRepository;
    private readonly RoleRepository _roleRepository;

    public UserRoleService(
        UserRoleRepository userRoleRepository,
        RoleRepository roleRepository)
    {
        _userRoleRepository = userRoleRepository;
        _roleRepository = roleRepository;
    }

    public async Task<List<RoleVM>> GetUserRolesAsync(int userId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(userId);
        return roles.Select(role => new RoleVM
        {
            RoleId = role.RoleId,
            RoleName = role.RoleName,
            NormalizedRoleName = role.NormalizedRoleName,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            IsActive = role.IsActive,
            CreatedAt = role.CreatedAt
        }).ToList();
    }

    public async Task<(bool Success, string Message)> AssignAsync(int userId, int roleId, int? assignedBy)
    {
        var userExists = await _userRoleRepository.UserExistsAsync(userId);
        if (!userExists)
        {
            return (false, "User not found or inactive.");
        }

        var roleExists = await _userRoleRepository.RoleExistsAsync(roleId);
        if (!roleExists)
        {
            return (false, "Role not found or inactive.");
        }

        var exists = await _userRoleRepository.ExistsAsync(userId, roleId);
        if (exists)
        {
            return (false, "Role is already assigned to the user.");
        }

        await _userRoleRepository.AssignAsync(userId, roleId, assignedBy);
        return (true, "Role assigned successfully.");
    }

    public async Task<(bool Success, string Message)> RemoveAsync(int userId, int roleId, int? currentUserId)
    {
        var role = await _roleRepository.GetByIdAsync(roleId);
        if (role == null)
        {
            return (false, "Role not found.");
        }

        return await _userRoleRepository.RemoveAsync(userId, roleId);
    }

    public async Task<(bool Success, string Message)> ReplaceAsync(int userId, List<int> roleIds, int? assignedBy, int? currentUserId)
    {
        var userExists = await _userRoleRepository.UserExistsAsync(userId);
        if (!userExists)
        {
            return (false, "User not found or inactive.");
        }

        foreach (var roleId in roleIds)
        {
            var roleExists = await _userRoleRepository.RoleExistsAsync(roleId);
            if (!roleExists)
            {
                return (false, $"Role {roleId} not found or inactive.");
            }
        }

        var result = await _userRoleRepository.ReplaceAsync(userId, roleIds, assignedBy);
        return result;
    }
}