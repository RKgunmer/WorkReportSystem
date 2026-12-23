using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;

namespace WorkReportSystem.Application.Services;

public class LookupService(IAppDbContext db) : ILookupService
{
    public async Task<IReadOnlyList<LookupItem>> GetWorkTypesAsync(CancellationToken ct) =>
        await db.WorkTypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.WorkTypeCode)
            .Select(x => new LookupItem(x.WorkTypeCode, x.WorkTypeName))
            .ToListAsync(ct);

    public IReadOnlyList<string> GetControlBoxTypes() => ReportDraftValidator.ControlBoxTypes;
}
