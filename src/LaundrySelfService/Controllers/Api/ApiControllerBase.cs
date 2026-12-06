using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers.Api;

/// <summary>
/// Shared conventions for every REST endpoint: JSON only, authenticated by
/// default and business failures mapped to ProblemDetails by the filter.
/// </summary>
[ApiController]
[Authorize]
[Produces("application/json")]
[ServiceFilter(typeof(ApiExceptionFilter))]
public abstract class ApiControllerBase : ControllerBase
{
}
