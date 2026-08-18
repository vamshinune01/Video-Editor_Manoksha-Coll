using Microsoft.AspNetCore.Mvc;

namespace CollectionMediaProcessor.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new HealthResponse("Healthy"));

    public sealed record HealthResponse(string Status);
}
