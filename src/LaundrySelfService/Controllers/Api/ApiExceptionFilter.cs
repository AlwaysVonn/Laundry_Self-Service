using LaundrySelfService.Data;
using LaundrySelfService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

/// <summary>
/// Translates service-layer failures into the same ProblemDetails shape the
/// built-in [ApiController] validation responses use, so API clients never see
/// HTML error pages or stack traces.
/// </summary>
public sealed class ApiExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (status, title, detail) = context.Exception switch
        {
            BusinessRuleException ex => (
                StatusCodes.Status409Conflict,
                "Aturan bisnis dilanggar",
                ex.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Konflik data",
                ConcurrencyExtensions.ChangedMessage),
            KeyNotFoundException ex => (
                StatusCodes.Status404NotFound,
                "Data tidak ditemukan",
                string.IsNullOrWhiteSpace(ex.Message) ? "Data yang diminta tidak ditemukan." : ex.Message),
            _ => (0, string.Empty, string.Empty)
        };

        if (status == 0)
        {
            return;
        }

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.HttpContext.Request.Path
        })
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };

        context.ExceptionHandled = true;
    }
}
