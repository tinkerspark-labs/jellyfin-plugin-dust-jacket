using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>What the statistics on the settings page are read from. Administrators only: it lists book names.</summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("DustJacket")]
public class StatisticsController : ControllerBase
{
    private readonly StatisticsService _statistics;

    public StatisticsController(StatisticsService statistics)
    {
        _statistics = statistics;
    }

    [HttpGet("Statistics")]
    public ActionResult<StatisticsReport> Get() => _statistics.Read();
}
