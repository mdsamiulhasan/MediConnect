using MediConnect.API.Repositories;
using MediConnect.API.Services.Dashboard;
using MediConnect.API.ViewModels.Reports;
namespace MediConnect.API.Services.Reports;

public sealed class DetailedReportsService
{
    private readonly DashboardService _authorization;
    private readonly DetailedReportsRepository _repository;
    public DetailedReportsService(DashboardService authorization, DetailedReportsRepository repository) { _authorization=authorization; _repository=repository; }
    public async Task<DetailedReportsVM> GetAsync(int callerId, DateOnly from, DateOnly to, int page, int pageSize)
    {
        await _authorization.EnsureAuthorizedAsync(callerId);
        return await _repository.GetAsync(from,to,page,pageSize);
    }
}
