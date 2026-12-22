using ChargeNanban.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController(AppDbContext dbContext, ILogger<HealthController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var dbStatus = "unreachable";
        var postgisVersion = (string?)null;

        try
        {
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            if (canConnect)
            {
                dbStatus = "connected";
                postgisVersion = await dbContext.Database
                    .SqlQueryRaw<string>("SELECT PostGIS_Lib_Version() AS \"Value\"")
                    .FirstOrDefaultAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            // Log details server-side only; never leak connection strings or stack traces to callers.
            logger.LogWarning(ex, "Health check database probe failed.");
        }

        return Ok(new
        {
            status = dbStatus == "connected" ? "ok" : "degraded",
            service = "ChargeNanban.Api",
            database = dbStatus,
            postgisVersion,
            timezone = "Asia/Kolkata",
            currency = "INR",
            timestampUtc = DateTimeOffset.UtcNow
        });
    }
}
