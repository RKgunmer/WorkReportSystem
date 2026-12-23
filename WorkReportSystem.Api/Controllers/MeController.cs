using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.Controllers;

[Route("api/me")]
public class MeController(IUserService users) : ApiControllerBase
{
    /// <summary>AUTH-01</summary>
    [HttpGet]
    public async Task<ActionResult<MeModel>> Get(CancellationToken ct) => await users.GetMeAsync(ct);
}
