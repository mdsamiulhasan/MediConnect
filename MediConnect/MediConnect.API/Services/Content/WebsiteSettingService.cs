using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Content;
using MediConnect.API.ViewModels.Content;
using WebsiteSettingModel = MediConnect.API.Models.Content.WebsiteSetting;

namespace MediConnect.API.Services.Content;

public class WebsiteSettingService
{
    private readonly WebsiteSettingRepository _repo;
    private readonly UserRoleRepository _userRoleRepository;
    public WebsiteSettingService(WebsiteSettingRepository repo, UserRoleRepository userRoleRepository)
    { _repo = repo; _userRoleRepository = userRoleRepository; }

    private static bool IsSuperAdmin(List<Role> roles) => roles.Any(r => r.IsActive && string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase));

    public async Task<(bool Ok, string? Error, List<WebsiteSettingVM>? Data)> GetAllAsync(int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", null);
        var list = await _repo.GetAllAsync();
        return (true, null, list.Select(x => new WebsiteSettingVM { SettingId=x.SettingId, SettingKey=x.SettingKey, SettingValue=x.SettingValue, Description=x.Description, ModifiedAt=x.ModifiedAt }).ToList());
    }

    public async Task<(bool Ok, string Message)> SaveAsync(int callerUserId, WebsiteSettingVM vm)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.");
        if (string.IsNullOrWhiteSpace(vm.SettingKey)) return (false, "Setting key is required.");
        var model = new WebsiteSettingModel { SettingId = vm.SettingId, SettingKey = vm.SettingKey.Trim(), SettingValue = vm.SettingValue?.Trim(), Description = vm.Description?.Trim() };
        if (vm.SettingId > 0)
        {
            var ok = await _repo.UpdateAsync(model, callerUserId);
            return ok ? (true, "Setting updated.") : (false, "Setting not found.");
        }
        await _repo.CreateAsync(model, callerUserId);
        return (true, "Setting created.");
    }

    public async Task<(bool Ok, string Message)> DeleteAsync(int callerUserId, int id)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.");
        var ok = await _repo.DeleteAsync(id);
        return ok ? (true, "Setting deleted.") : (false, "Setting not found.");
    }
}
