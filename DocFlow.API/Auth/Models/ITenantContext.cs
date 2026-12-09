namespace DocFlow.API.Auth.Models
{
    public interface ITenantContext
    {
        string TenantId { get; }
    }

    public sealed class TenantContext : ITenantContext
    {
        private string? _tenantId;

        public string TenantId
        {
            get => _tenantId ?? throw new InvalidOperationException("TenantId has not been resolved for the current request.");
            internal set => _tenantId = value;
        }
    }
}
