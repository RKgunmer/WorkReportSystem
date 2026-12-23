using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface ILookupService
{
    Task<IReadOnlyList<LookupItem>> GetWorkTypesAsync(CancellationToken ct);   // LOOKUP-01
    IReadOnlyList<string> GetControlBoxTypes();                                // LOOKUP-02
}
