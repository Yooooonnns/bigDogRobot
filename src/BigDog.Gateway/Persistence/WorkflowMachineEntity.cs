namespace BigDog.Gateway.Persistence;

public sealed class WorkflowMachineEntity
{
    public string MachineId { get; set; } = string.Empty;
    public string PackingPoint { get; set; } = string.Empty;
    public string DeliveryPoint { get; set; } = "WAREHOUSE";
    public bool ChecklistCompleted { get; set; }
    public string WorkflowStatus { get; set; } = "waiting_checklist";
    public string? CurrentOperatorId { get; set; }
    public DateTimeOffset LastUpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
