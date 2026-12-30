using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IUserService
{
    Task<MeModel> GetMeAsync(CancellationToken ct);
    Task DeactivateAsync(Guid userId, CancellationToken ct);   // USER-01
    Task ActivateAsync(Guid userId, CancellationToken ct);     // USER-02
}
