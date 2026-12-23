using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IUserService
{
    Task<MeModel> GetMeAsync(CancellationToken ct);
}
