using BigDog.Contracts;

namespace BigDog.Gateway.Workflow;

public interface IWorkflowService
{
    IReadOnlyCollection<WorkflowMachineState> GetStates();
    Task<WorkflowMachineState> CompleteChecklistAsync(string machineId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> CallRobotAsync(string machineId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> SendToWarehouseAsync(string machineId, CancellationToken cancellationToken = default);
}
