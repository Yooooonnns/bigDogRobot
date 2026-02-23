using BigDog.Contracts;
using BigDog.Gateway.Persistence;
using BigDog.Gateway.Robotics;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;

namespace BigDog.Gateway.Workflow;

public sealed class WorkflowService : IWorkflowService
{
    private const string WarehousePoint = "WAREHOUSE";
    private const int MaxEvents = 200;
    private const string WaitingChecklist = "waiting_checklist";
    private const string ReadyToCall = "ready_to_call";
    private const string RobotCalledToPacking = "robot_called_to_packing";
    private const string DeliveredToWarehouse = "delivered_to_warehouse";
    private static readonly (string MachineId, string PackingPoint)[] DefaultMachineDefinitions =
    [
        ("Omega", "PACKING_OMEGA"),
        ("Zeta1", "PACKING_ZETA1"),
        ("Zeta2", "PACKING_ZETA2"),
        ("Linquan", "PACKING_LINQUAN")
    ];

    private readonly IRobotCommandService _robotCommandService;
    private readonly IDbContextFactory<WorkflowDbContext> _dbContextFactory;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, WorkflowMachineState> _states;
    private readonly ConcurrentQueue<WorkflowEvent> _events = new();

    public WorkflowService(IRobotCommandService robotCommandService, IDbContextFactory<WorkflowDbContext> dbContextFactory)
    {
        _robotCommandService = robotCommandService;
        _dbContextFactory = dbContextFactory;
        _states = new Dictionary<string, WorkflowMachineState>(StringComparer.OrdinalIgnoreCase);

        InitializeFromPersistence();
    }

    public IReadOnlyCollection<WorkflowMachineState> GetStates()
    {
        return _states.Values.OrderBy(x => x.MachineId).ToArray();
    }

    public IReadOnlyCollection<WorkflowEvent> GetEvents(int limit = 50)
    {
        return _events
            .OrderByDescending(e => e.TimestampUtc)
            .Take(Math.Clamp(limit, 1, MaxEvents))
            .ToArray();
    }

    public async Task<WorkflowMachineState> UpdateCurrentOperatorAsync(string machineId, string operatorId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operatorId))
        {
            throw new InvalidOperationException("Operator ID is required.");
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);
            var normalized = operatorId.Trim();

            if (string.Equals(state.CurrentOperatorId, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return state;
            }

            var updated = state with
            {
                CurrentOperatorId = normalized,
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };

            _states[state.MachineId] = updated;
            var workflowEvent = AppendEvent(updated.MachineId, "operator_updated", updated.WorkflowStatus, $"operator={normalized};");
            await PersistStateAndEventAsync(updated, workflowEvent, cancellationToken);
            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<WorkflowMachineState> ClearCurrentOperatorAsync(string machineId, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);

            if (string.IsNullOrWhiteSpace(state.CurrentOperatorId))
            {
                return state;
            }

            var updated = state with
            {
                CurrentOperatorId = null,
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };

            _states[state.MachineId] = updated;
            var workflowEvent = AppendEvent(updated.MachineId, "operator_cleared", updated.WorkflowStatus, "operator cleared (shift ended);");
            await PersistStateAndEventAsync(updated, workflowEvent, cancellationToken);
            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<WorkflowMachineState> CompleteChecklistAsync(string machineId, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);

            if (state.ChecklistCompleted && state.WorkflowStatus is ReadyToCall or RobotCalledToPacking or DeliveredToWarehouse)
            {
                return state;
            }

            if (!string.Equals(state.WorkflowStatus, WaitingChecklist, StringComparison.OrdinalIgnoreCase))
            {
                throw new WorkflowConflictException($"Checklist completion is not allowed from state '{state.WorkflowStatus}'.");
            }

            var updated = state with
            {
                ChecklistCompleted = true,
                WorkflowStatus = ReadyToCall,
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };
            _states[state.MachineId] = updated;

            var workflowEvent = AppendEvent(updated.MachineId, "checklist_completed", updated.WorkflowStatus, $"Checklist completed for {updated.PackingPoint}.");
            await PersistStateAndEventAsync(updated, workflowEvent, cancellationToken);
            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<WorkflowMachineState> CallRobotAsync(string machineId, string operatorId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operatorId))
        {
            throw new InvalidOperationException("Operator ID is required to call the robot.");
        }

        WorkflowMachineState updated;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);

            if (string.Equals(state.WorkflowStatus, RobotCalledToPacking, StringComparison.OrdinalIgnoreCase)
                || string.Equals(state.WorkflowStatus, DeliveredToWarehouse, StringComparison.OrdinalIgnoreCase))
            {
                return state;
            }

            if (!state.ChecklistCompleted || !string.Equals(state.WorkflowStatus, ReadyToCall, StringComparison.OrdinalIgnoreCase))
            {
                throw new WorkflowConflictException(
                    $"Call robot is allowed only from '{ReadyToCall}' state. Current state: '{state.WorkflowStatus}'.");
            }

            updated = state with
            {
                WorkflowStatus = RobotCalledToPacking,
                CurrentOperatorId = operatorId.Trim(),
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };

            await _robotCommandService.ReachPointAsync(updated.PackingPoint, cancellationToken);

            _states[state.MachineId] = updated;
            var workflowEvent = AppendEvent(
                updated.MachineId,
                "robot_called",
                updated.WorkflowStatus,
                $"operator={operatorId}; destination={updated.PackingPoint};");
            await PersistStateAndEventAsync(updated, workflowEvent, cancellationToken);
            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<WorkflowMachineState> AdvanceFromMachineAsync(string machineId, string operatorId, string? boxId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operatorId))
        {
            throw new InvalidOperationException("Operator ID is required to advance the robot.");
        }

        WorkflowMachineState updated;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var state = GetExisting(machineId);

            if (string.Equals(state.WorkflowStatus, DeliveredToWarehouse, StringComparison.OrdinalIgnoreCase))
            {
                return state;
            }

            if (!state.ChecklistCompleted || !string.Equals(state.WorkflowStatus, RobotCalledToPacking, StringComparison.OrdinalIgnoreCase))
            {
                throw new WorkflowConflictException(
                    $"Warehouse delivery is allowed only from '{RobotCalledToPacking}' state. Current state: '{state.WorkflowStatus}'.");
            }

            updated = state with
            {
                WorkflowStatus = DeliveredToWarehouse,
                CurrentOperatorId = operatorId.Trim(),
                LastUpdatedUtc = DateTimeOffset.UtcNow
            };

            var nextCaller = _states.Values
                .Where(x => !string.Equals(x.MachineId, state.MachineId, StringComparison.OrdinalIgnoreCase)
                            && x.ChecklistCompleted
                            && string.Equals(x.WorkflowStatus, ReadyToCall, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.LastUpdatedUtc)
                .FirstOrDefault();

            var destination = nextCaller?.PackingPoint ?? WarehousePoint;
            await _robotCommandService.ReachPointAsync(destination, cancellationToken);

            _states[state.MachineId] = updated;
            var details = $"operator={operatorId}; box={(string.IsNullOrWhiteSpace(boxId) ? "n/a" : boxId)}; destination={destination};";
            var workflowEvent = AppendEvent(updated.MachineId, "advance_from_machine", updated.WorkflowStatus, details);
            await PersistStateAndEventAsync(updated, workflowEvent, cancellationToken);

            if (nextCaller is not null)
            {
                var promoted = nextCaller with
                {
                    WorkflowStatus = RobotCalledToPacking,
                    LastUpdatedUtc = DateTimeOffset.UtcNow
                };
                _states[promoted.MachineId] = promoted;

                var nextEvent = AppendEvent(
                    promoted.MachineId,
                    "robot_assigned_from_queue",
                    promoted.WorkflowStatus,
                    $"source={updated.MachineId}; destination={promoted.PackingPoint};");
                await PersistStateAndEventAsync(promoted, nextEvent, cancellationToken);
            }

            return updated;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyCollection<WorkflowMachineState>> ResetAllAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var keys = _states.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var key in keys)
            {
                _states[key] = CreateInitial(key, ResolvePackingPoint(key));
            }

            var workflowEvent = AppendEvent(machineId: null, action: "shift_reset", status: WaitingChecklist, details: "All machine workflows reset.");
            await PersistResetAsync(workflowEvent, cancellationToken);
            return _states.Values.OrderBy(x => x.MachineId).ToArray();
        }
        finally
        {
            _lock.Release();
        }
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
            WorkflowStatus = WaitingChecklist,
            CurrentOperatorId = null,
            LastUpdatedUtc = DateTimeOffset.UtcNow
        };
    }

    private static string ResolvePackingPoint(string machineId)
    {
        var match = DefaultMachineDefinitions.FirstOrDefault(x => string.Equals(x.MachineId, machineId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(match.PackingPoint))
        {
            return match.PackingPoint;
        }

        return $"PACKING_{machineId.ToUpperInvariant()}";
    }

    private WorkflowEvent AppendEvent(string? machineId, string action, string status, string? details)
    {
        var workflowEvent = new WorkflowEvent
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            MachineId = machineId,
            Action = action,
            Status = status,
            Details = details
        };

        _events.Enqueue(workflowEvent);

        while (_events.Count > MaxEvents && _events.TryDequeue(out _))
        {
        }

        return workflowEvent;
    }

    private void InitializeFromPersistence()
    {
        using var dbContext = _dbContextFactory.CreateDbContext();
        dbContext.Database.EnsureCreated();

        var persistedStates = dbContext.WorkflowMachines
            .AsNoTracking()
            .ToDictionary(x => x.MachineId, x => x, StringComparer.OrdinalIgnoreCase);

        var statesAdded = false;
        foreach (var (machineId, packingPoint) in DefaultMachineDefinitions)
        {
            if (persistedStates.TryGetValue(machineId, out var persisted))
            {
                _states[machineId] = ToContract(persisted);
                continue;
            }

            var created = CreateInitial(machineId, packingPoint);
            _states[machineId] = created;
            dbContext.WorkflowMachines.Add(ToEntity(created));
            statesAdded = true;
        }

        if (statesAdded)
        {
            dbContext.SaveChanges();
        }

        var latestEvents = dbContext.WorkflowEvents
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Take(MaxEvents)
            .ToList();

        foreach (var workflowEvent in latestEvents.OrderBy(x => x.Id))
        {
            _events.Enqueue(ToContract(workflowEvent));
        }
    }

    private async Task PersistStateAndEventAsync(WorkflowMachineState state, WorkflowEvent workflowEvent, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await dbContext.WorkflowMachines.FirstOrDefaultAsync(x => x.MachineId == state.MachineId, cancellationToken);
        if (existing is null)
        {
            dbContext.WorkflowMachines.Add(ToEntity(state));
        }
        else
        {
            existing.PackingPoint = state.PackingPoint;
            existing.DeliveryPoint = state.DeliveryPoint;
            existing.ChecklistCompleted = state.ChecklistCompleted;
            existing.WorkflowStatus = state.WorkflowStatus;
            existing.CurrentOperatorId = state.CurrentOperatorId;
            existing.LastUpdatedUtc = state.LastUpdatedUtc;
        }

        dbContext.WorkflowEvents.Add(ToEntity(workflowEvent));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task PersistResetAsync(WorkflowEvent workflowEvent, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var existingStates = await dbContext.WorkflowMachines.ToDictionaryAsync(x => x.MachineId, x => x, cancellationToken);
        foreach (var state in _states.Values)
        {
            if (existingStates.TryGetValue(state.MachineId, out var existing))
            {
                existing.PackingPoint = state.PackingPoint;
                existing.DeliveryPoint = state.DeliveryPoint;
                existing.ChecklistCompleted = state.ChecklistCompleted;
                existing.WorkflowStatus = state.WorkflowStatus;
                existing.CurrentOperatorId = state.CurrentOperatorId;
                existing.LastUpdatedUtc = state.LastUpdatedUtc;
            }
            else
            {
                dbContext.WorkflowMachines.Add(ToEntity(state));
            }
        }

        dbContext.WorkflowEvents.Add(ToEntity(workflowEvent));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static WorkflowMachineState ToContract(WorkflowMachineEntity entity)
    {
        return new WorkflowMachineState
        {
            MachineId = entity.MachineId,
            PackingPoint = entity.PackingPoint,
            DeliveryPoint = entity.DeliveryPoint,
            ChecklistCompleted = entity.ChecklistCompleted,
            WorkflowStatus = entity.WorkflowStatus,
            CurrentOperatorId = entity.CurrentOperatorId,
            LastUpdatedUtc = entity.LastUpdatedUtc
        };
    }

    private static WorkflowMachineEntity ToEntity(WorkflowMachineState state)
    {
        return new WorkflowMachineEntity
        {
            MachineId = state.MachineId,
            PackingPoint = state.PackingPoint,
            DeliveryPoint = state.DeliveryPoint,
            ChecklistCompleted = state.ChecklistCompleted,
            WorkflowStatus = state.WorkflowStatus,
            CurrentOperatorId = state.CurrentOperatorId,
            LastUpdatedUtc = state.LastUpdatedUtc
        };
    }

    private static WorkflowEvent ToContract(WorkflowEventEntity entity)
    {
        return new WorkflowEvent
        {
            TimestampUtc = entity.TimestampUtc,
            MachineId = entity.MachineId,
            Action = entity.Action,
            Status = entity.Status,
            Details = entity.Details
        };
    }

    private static WorkflowEventEntity ToEntity(WorkflowEvent workflowEvent)
    {
        return new WorkflowEventEntity
        {
            TimestampUtc = workflowEvent.TimestampUtc,
            MachineId = workflowEvent.MachineId,
            Action = workflowEvent.Action,
            Status = workflowEvent.Status,
            Details = workflowEvent.Details
        };
    }
}
