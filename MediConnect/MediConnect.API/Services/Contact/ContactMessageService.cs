using MediConnect.API.Models.Authorization;
using MediConnect.API.Repositories.Authorization;
using MediConnect.API.Repositories.Contact;
using MediConnect.API.ViewModels.Contact;

namespace MediConnect.API.Services.Contact;

public class ContactMessageService
{
    private readonly ContactMessageRepository _repo;
    private readonly UserRoleRepository _userRoleRepository;

    public ContactMessageService(ContactMessageRepository repo, UserRoleRepository userRoleRepository)
    {
        _repo = repo;
        _userRoleRepository = userRoleRepository;
    }

    private static bool IsSuperAdmin(List<Role> roles)
        => roles.Any(r => string.Equals(r.NormalizedRoleName, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && r.IsActive);

    private static ContactMessageVM Map(Models.Contact.ContactMessage m) => new()
    {
        ContactMessageId = m.ContactMessageId,
        SenderName = m.SenderName,
        SenderEmail = m.SenderEmail,
        SenderPhone = m.SenderPhone,
        Subject = m.Subject,
        Message = m.Message,
        IsRead = m.IsRead,
        CreatedAt = m.CreatedAt
    };

    public async Task<(bool Ok, string? Error, List<ContactMessageVM>? Data)> GetAllAsync(int callerUserId, string? search = null, DateTime? fromDate = null, DateTime? toDate = null, bool? isRead = null)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", null);
        var list = await _repo.GetAllAsync(search, fromDate, toDate, isRead);
        return (true, null, list.Select(Map).ToList());
    }

    public async Task<(bool Ok, string? Error, ContactMessageVM? Data)> GetByIdAsync(long id, int callerUserId)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.", null);
        var item = await _repo.GetByIdAsync(id);
        if (item == null) return (false, "Contact message not found.", null);
        return (true, null, Map(item));
    }

    public async Task<(bool Ok, string Message)> SetReadStatusAsync(long id, int callerUserId, bool isRead)
    {
        var roles = await _userRoleRepository.GetUserRolesAsync(callerUserId);
        if (!IsSuperAdmin(roles)) return (false, "Access denied.");
        var existing = await _repo.GetByIdAsync(id);
        if (existing == null) return (false, "Contact message not found.");
        var ok = await _repo.SetReadStatusAsync(id, isRead);
        return ok ? (true, isRead ? "Message marked as read." : "Message marked as unread.") : (false, "Failed to update message.");
    }
}
