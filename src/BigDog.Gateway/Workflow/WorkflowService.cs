using BigDog.Contracts;
using BigDog.Gateway.Robotics;

namespace BigDog.Gateway.Workflow;

public sealed class WorkflowService : IWorkflowService
{
    private const string WarehousePoint = "WAREHOUSE";

    private readonly IRobotCommandService _robotCommandService;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, WorkflowMachineState> _states;

    public WorkflowService(IRobotCommandService robotCommandService)
    {
        _robotCommandService = robotCommandService;
        _states = new Dictionary<string, WorkflowMachineState>(StringComparer.OrdinalIgnoreCase)
        {
            ["M1"] = CreateInitial("M1", "PACKING_M1"),
            ["M2"] = CreateInitial("M2", "PACKING_M2"),
            ["M3"] = CreateInitial("M3", "PACKING_M3"),
            ["M4"] = CreateInitial("M4", "PACKING_M4")
        };
    }

    public IReadOnlyCollection<WorkflowMachineState> GetStates()
    {
        return _states.Values.OrderBy(x => x.MachineId).ToArray();
    }

    public async Task<WorkflowMachineState> CompleteChecklistAsync(string machineId, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);
            var updated = state with
            {
                ChecklistCompleted = true,
                WorkflowStatus = "ready_to_call",
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _states[state.MachineId] = updated;
            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<WorkflowMachineState> CallRobotAsync(string machineId, CancellationToken cancellationToken = default)
    {
        WorkflowMachineState updated;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);
            if (!state.ChecklistCompleted)
            {
                throw new InvalidOperationException("Checklist must be completed before calling robot.");
            }

            updated = state with
            {
                WorkflowStatus = "robot_called_to_packing",
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _states[state.MachineId] = updated;
        }
        finally
        {
            _lock.Release();
        }

        await _robotCommandService.ReachPointAsync(updated.PackingPoint, cancellationToken);
        return updated;
    }

    public async Task<WorkflowMachineState> SendToWarehouseAsync(string machineId, CancellationToken cancellationToken = default)
    {
        WorkflowMachineState updated;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);
            if (!state.ChecklistCompleted)
            {
                throw new InvalidOperationException("Checklist must be completed before delivery.");
            }

            updated = state with
            {
                WorkflowStatus = "delivered_to_warehouse",
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _states[state.MachineId] = updated;
        }
        finally
        {
            _lock.Release();
        }

        await _robotCommandService.ReachPointAsync(WarehousePoint, cancellationToken);
        return updated;
    }

    private WorkflowMachineState GetExisting(string machineId)
    {
        if (_states.TryGetValue(machineId, out var state))
        {
            return state;
        }

        throw new KeyNotFoundException($"Unknown machine ID '{machineId}'.");
    }

    private static WorkflowMachineState CreateInitial(string machineId, string packingPoint)
    {
        return new WorkflowMachineState
        {
            MachineId = machineId,
            PackingPoint = packingPoint,
            DeliveryPoint = WarehousePoint,
            ChecklistCompleted = false,
            WorkflowStatus = "waiting_checklist",
            LastUpdatedUtc = DateTimeOffset.UtcNow
        };
    }
}
