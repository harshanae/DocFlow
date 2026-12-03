namespace DocFlow.API.Auth.Models
{
    public interface ITenantContext
    {
        string TenantId { get; }
    }

    public sealed class HttpTenantContext(IHttpContextAccessor accessor) : ITenantContext
    {
        public string TenantId => accessor.HttpContext?.User.FindFirst("tenant_id")?.Value ??
                                    throw new UnauthorizedAccessException("Missing tenant_id claim");
    }
}