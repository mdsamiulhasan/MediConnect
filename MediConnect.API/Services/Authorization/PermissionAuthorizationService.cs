using MediConnect.API.Repositories.Authorization;

namespace MediConnect.API.Services.Authorization;

public class PermissionAuthorizationService
{
    private readonly AuthorizationRepository _authorizationRepository;

    public PermissionAuthorizationService(AuthorizationRepository authorizationRepository)
    {
        _authorizationRepository = authorizationRepository;
    }

    public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(permissionCode))
        {
            return false;
        }

        return await _authorizationRepository.HasPermissionAsync(userId, permissionCode);
    }
}