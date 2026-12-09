using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Produces("application/json")]
public sealed class ReportsController(ReportService reports) : ControllerBase
{
    /// <summary>Headline numbers, claims by status and loss ratio by product.</summary>
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken ct) => reports.GetDashboardAsync(ct);
}
