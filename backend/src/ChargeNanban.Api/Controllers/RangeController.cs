using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/range")]
public class RangeController(IRoutingService routingService) : ControllerBase
{
    [HttpPost("check")]
    public async Task<IActionResult> CheckRange(
        [FromBody] RangeCheckRequest request,
        CancellationToken cancellationToken)
    {
        var route = await routingService.GetRouteAsync(
            request.OriginLat,
            request.OriginLon,
            request.DestLat,
            request.DestLon,
            cancellationToken);

        var calculation = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: request.BatteryCapacityKwh,
            CurrentPercent: request.CurrentPercent,
            EfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
            DistanceKm: route.DistanceKm,
            DetourKm: request.DetourKm,
            ChargerKw: request.ChargerKw));

        return Ok(new RangeCheckResponse(route, calculation));
    }
}
