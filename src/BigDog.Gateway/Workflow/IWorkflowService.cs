using BigDog.Contracts;

namespace BigDog.Gateway.Workflow;

public interface IWorkflowService
{
    IReadOnlyCollection<WorkflowMachineState> GetStates();
    IReadOnlyCollection<WorkflowEvent> GetEvents(int limit = 50);
    Task<WorkflowMachineState> UpdateCurrentOperatorAsync(string machineId, string operatorId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> ClearCurrentOperatorAsync(string machineId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> CompleteChecklistAsync(string machineId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> CallRobotAsync(string machineId, string operatorId, CancellationToken cancellationToken = default);
    Task<WorkflowMachineState> AdvanceFromMachineAsync(string machineId, string operatorId, string? boxId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<WorkflowMachineState>> ResetAllAsync(CancellationToken cancellationToken = default);
}
