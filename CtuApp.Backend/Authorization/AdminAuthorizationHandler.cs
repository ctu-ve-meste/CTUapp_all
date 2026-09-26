using Microsoft.AspNetCore.Authorization;

namespace CtuApp.Backend.Authorization;

public class AdminRequirement : IAuthorizationRequirement
{
}

// Admin přístup se nyní uděluje výhradně přes standardně ověřený (podepsaný, s expirací) JWT,
// ne přes statické sdílené heslo posílané jako Bearer token na každý request.
// Token buď patří registrovanému admin zařízení (claim "DeviceId"), nebo byl vydán
// přes POST /api/admin/login (claim "AdminAccess") s krátkou expirací - viz AdminController.
public class AdminAuthorizationHandler : AuthorizationHandler<AdminRequirement>
{
    private readonly IConfiguration _config;

    public AdminAuthorizationHandler(IConfiguration config)
    {
        _config = config;
    }

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        // Handler nesmí důvěřovat ničemu, co nebylo ověřeno JwtBearer middlewarem (podpis, expirace, issuer, audience).
        if (!context.User.Identity?.IsAuthenticated ?? true)
        {
            return Task.CompletedTask;
        }

        var currentDeviceId = context.User.FindFirst("DeviceId")?.Value;
        var allowedAdminId = _config["Admin:DeviceId"];

        if (!string.IsNullOrEmpty(currentDeviceId) && !string.IsNullOrEmpty(allowedAdminId) && currentDeviceId == allowedAdminId)
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var adminAccessClaim = context.User.FindFirst("AdminAccess")?.Value;
        if (adminAccessClaim == "true")
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
