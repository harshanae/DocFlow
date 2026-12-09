using DocFlow.API.Auth.Models;

namespace DocFlow.API.Auth
{
    public sealed class TenantResolutionMiddleware(
        RequestDelegate next,
        ILogger<TenantResolutionMiddleware> logger)
    {
        public async Task InvokeAsync(HttpContext context, TenantContext tenantContext)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var tenantId = context.User.FindFirst("tenant_id")?.Value;
                
                if (string.IsNullOrWhiteSpace(tenantId))
                {
                    logger.LogWarning(
                        "Authenticated request to {Path} is missing required 'tenant_id' claim.",
                        context.Request.Path);

                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "invalid_token",
                        detail = "Missing required 'tenant_id' claim."
                    });
                    return;
                }

                tenantContext.TenantId = tenantId;
            }

            await next(context);
        }
    }
}
