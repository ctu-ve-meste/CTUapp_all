using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CtuApp.Backend.Filters;

/// <summary>
/// Token bez claimu DeviceId (např. admin token) vyhazoval v controllerech UnauthorizedAccessException,
/// která končila jako 500. Teď z ní je 401.
/// </summary>
public sealed class UnauthorizedExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not UnauthorizedAccessException) return;
        context.Result = new UnauthorizedResult();
        context.ExceptionHandled = true;
    }
}
