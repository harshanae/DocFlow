namespace DocFlow.Domain.Abstractions;

public interface ITenantContext
{
    string? TenantId { get; }
}