using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CtuApp.Backend.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ApiKeyAttribute : Attribute, IAsyncActionFilter
{
    private const string APIKEYNAME = "X-Api-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var hasAllowAnonymous = context.ActionDescriptor.EndpointMetadata
            .Any(em => em.GetType() == typeof(AllowAnonymousAttribute));
        if (hasAllowAnonymous)
        {
            // Pokud ano, přeskočíme kontrolu klíče a pustíme požadavek dál
            await next();
            return;
        }
        // 1. Má požadavek naši hlavičku?
        if (!context.HttpContext.Request.Headers.TryGetValue(APIKEYNAME, out var extractedApiKey))
        {
            context.Result = new ContentResult() { StatusCode = 401, Content = "API Key chybi." };
            return;
        }

        // 2. Je ten klíč správný? (Heslo si nastavíš v appsettings.json nebo Dockeru)
        var appSettings = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var apiKey = appSettings.GetValue<string>("ApiKey");

        if (!apiKey.Equals(extractedApiKey))
        {
            context.Result = new ContentResult() { StatusCode = 401, Content = "Neopravneny pristup." };
            return;
        }

        await next();
    }
}