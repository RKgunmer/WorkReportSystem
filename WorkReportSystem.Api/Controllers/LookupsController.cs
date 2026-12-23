using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.Controllers;

[Route("api/lookups")]
public class LookupsController(ILookupService lookups) : ApiControllerBase
{
    /// <summary>LOOKUP-01</summary>
    [HttpGet("work-types")]
    public async Task<ActionResult<IReadOnlyList<LookupItem>>> WorkTypes(CancellationToken ct) =>
        Ok(await lookups.GetWorkTypesAsync(ct));

    /// <summary>LOOKUP-02</summary>
    [HttpGet("control-box-types")]
    public ActionResult<IReadOnlyList<string>> ControlBoxTypes() => Ok(lookups.GetControlBoxTypes());
}
