using BigDog.Contracts;
using BigDog.Gateway.Persistence;
using BigDog.Gateway.Robotics;
using BigDog.Gateway.Workflow;
using Microsoft.EntityFrameworkCore;

namespace BigDog.Gateway.Tests;

public sealed class WorkflowServiceTests
{
    [Fact]
    public async Task CallRobot_WithoutChecklist_ThrowsConflict()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        await Assert.ThrowsAsync<WorkflowConflictException>(() => service.CallRobotAsync("Omega", "OP-01"));
        Assert.Empty(robot.ReachPoints);
    }

    [Fact]
    public async Task Advance_WithoutRobotCalled_ThrowsConflict()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        await service.CompleteChecklistAsync("Omega");

        await Assert.ThrowsAsync<WorkflowConflictException>(() => service.AdvanceFromMachineAsync("Omega", "OP-01", "BX-1"));
        Assert.Empty(robot.ReachPoints);
    }

    [Fact]
    public async Task HappyPath_TransitionsAndCommands_AreCorrect()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        var ready = await service.CompleteChecklistAsync("Omega");
        Assert.Equal("ready_to_call", ready.WorkflowStatus);

        var called = await service.CallRobotAsync("Omega", "OP-01");
        Assert.Equal("robot_called_to_packing", called.WorkflowStatus);
        Assert.Contains("PACKING_OMEGA", robot.ReachPoints);

        var delivered = await service.AdvanceFromMachineAsync("Omega", "OP-01", "BX-1");
        Assert.Equal("delivered_to_warehouse", delivered.WorkflowStatus);
        Assert.Contains("WAREHOUSE", robot.ReachPoints);
    }

    [Fact]
    public async Task CallRobot_IsIdempotent_AfterFirstSuccess()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        await service.CompleteChecklistAsync("Omega");
        await service.CallRobotAsync("Omega", "OP-01");
        var countAfterFirstCall = robot.ReachPoints.Count;

        var second = await service.CallRobotAsync("Omega", "OP-01");

        Assert.Equal("robot_called_to_packing", second.WorkflowStatus);
        Assert.Equal(countAfterFirstCall, robot.ReachPoints.Count);
    }

    [Fact]
    public async Task Advance_IsIdempotent_AfterFirstSuccess()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        await service.CompleteChecklistAsync("Omega");
        await service.CallRobotAsync("Omega", "OP-01");
        await service.AdvanceFromMachineAsync("Omega", "OP-01", "BX-1");
        var countAfterFirstDelivery = robot.ReachPoints.Count;

        var second = await service.AdvanceFromMachineAsync("Omega", "OP-01", "BX-2");

        Assert.Equal("delivered_to_warehouse", second.WorkflowStatus);
        Assert.Equal(countAfterFirstDelivery, robot.ReachPoints.Count);
    }

    [Fact]
    public async Task Advance_SendsRobotToNextCaller_WhenAvailable()
    {
        var robot = new FakeRobotCommandService();
        var service = CreateService(robot);

        await service.CompleteChecklistAsync("Omega");
        await service.CompleteChecklistAsync("Zeta1");
        await service.CallRobotAsync("Omega", "OP-01");

        await service.AdvanceFromMachineAsync("Omega", "OP-01", "BX-99");

        Assert.Contains("PACKING_ZETA1", robot.ReachPoints);

        var zeta1 = service.GetStates().Single(x => x.MachineId == "Zeta1");
        Assert.Equal("robot_called_to_packing", zeta1.WorkflowStatus);
    }

    private sealed class FakeRobotCommandService : IRobotCommandService
    {
        public List<string> ReachPoints { get; } = new();

        public Task ReachPointAsync(string pointName, CancellationToken cancellationToken = default)
        {
            ReachPoints.Add(pointName);
            return Task.CompletedTask;
        }

        public Task ChargeAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<RobotMapSnapshot> DownloadMapAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new RobotMapSnapshot());
        }
    }

    private static WorkflowService CreateService(FakeRobotCommandService robotCommandService)
    {
        var options = new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlite($"Data Source={Path.GetTempFileName()}")
            .Options;

        var factory = new TestDbContextFactory(options);
        return new WorkflowService(robotCommandService, factory);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<WorkflowDbContext>
    {
        private readonly DbContextOptions<WorkflowDbContext> _options;

        public TestDbContextFactory(DbContextOptions<WorkflowDbContext> options)
        {
            _options = options;
        }

        public WorkflowDbContext CreateDbContext()
        {
            return new WorkflowDbContext(_options);
        }

        public Task<WorkflowDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(CreateDbContext());
        }
    }
}
