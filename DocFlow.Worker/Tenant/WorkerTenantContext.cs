using DocFlow.Domain.Abstractions;

namespace DocFlow_Worker.Tenant
{
    public class WorkerTenantContext: ITenantContext
    {
        public string? TenantId { get; private set; }
        public void SetTenant(string? tenantId)
        {
            TenantId = tenantId;
        }
    }
}
