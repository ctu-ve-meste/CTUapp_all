using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using System.Security.Cryptography;
using System.Text;

namespace CtuApp.Backend.Authorization;

public class AdminRequirement : IAuthorizationRequirement
{
}

public class AdminAuthorizationHandler : AuthorizationHandler<AdminRequirement>
{
    private readonly IConfiguration _config;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AdminAuthorizationHandler(IConfiguration config, IHttpContextAccessor httpContextAccessor)
    {
        _config = config;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        var currentDeviceId = context.User.FindFirst("DeviceId")?.Value;
        var allowedAdminId = _config["Admin:DeviceId"];

        if (!string.IsNullOrEmpty(currentDeviceId) && !string.IsNullOrEmpty(allowedAdminId) && currentDeviceId == allowedAdminId)
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var httpContext = _httpContextAccessor.HttpContext;
        var authHeader = httpContext?.Request.Headers["Authorization"].FirstOrDefault();
        var allowedPassword = _config["Admin:WebPassword"];

        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ") && !string.IsNullOrEmpty(allowedPassword))
        {
            var token = authHeader.Substring("Bearer ".Length).Trim();
            var tokenBytes = Encoding.UTF8.GetBytes(token);
            var expectedBytes = Encoding.UTF8.GetBytes(allowedPassword);
            if (tokenBytes.Length == expectedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(tokenBytes, expectedBytes))
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}
