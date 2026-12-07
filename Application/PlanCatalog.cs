namespace Bryllupsbordplan.Application;

public sealed record SavedPlan(Guid Id, string Name);

public sealed record PlanCatalog(IReadOnlyList<SavedPlan> Plans, Guid ActivePlanId);

public interface IPlanCatalog
{
    Task<PlanCatalog> ReadAsync();
    Task SelectAsync(Guid id);
    Task<Guid> CreateAsync(string name, Guid? copyFrom = null);
    Task<PlanCatalog> RenameAsync(Guid id, string name);
    Task<Guid> DeleteAsync(Guid id);
}
