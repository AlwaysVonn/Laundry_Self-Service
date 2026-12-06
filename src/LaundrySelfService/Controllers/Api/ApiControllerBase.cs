using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers.Api;

/// <summary>
/// Shared conventions for every REST endpoint: authenticated by default and
/// business failures mapped to ProblemDetails by the filter. JSON is the only
/// configured formatter, so successful responses stay application/json while
/// ProblemDetails results keep their application/problem+json content type.
/// </summary>
[ApiController]
[Authorize]
[ServiceFilter(typeof(ApiExceptionFilter))]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Clamps paging input so a client cannot request an unbounded page.</summary>
    protected static (int Page, int PageSize, int Skip) Paging(int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = pageSize <= 0 ? 25 : Math.Min(pageSize, 100);
        return (page, pageSize, (page - 1) * pageSize);
    }
}
