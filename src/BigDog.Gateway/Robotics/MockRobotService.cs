using BigDog.Contracts;
using BigDog.Gateway.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace BigDog.Gateway.Robotics;

public sealed class MockRobotService : BackgroundService, IRobotCommandService, IRobotStateProvider
{
    private readonly IHubContext<RobotHub, IRobotHubClient> _hubContext;
    private readonly ILogger<MockRobotService> _logger;
    private readonly Random _random = new();

    public MockRobotService(IHubContext<RobotHub, IRobotHubClient> hubContext, ILogger<MockRobotService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public bool IsConnected { get; private set; } = true;

    public DateTimeOffset? LastRobotMessageAt { get; private set; }

    public RobotTelemetry? LatestTelemetry { get; private set; }

    public RobotMapSnapshot? LatestMapSnapshot { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IsConnected = true;
        LatestMapSnapshot ??= BuildDefaultMapSnapshot();
        LatestTelemetry ??= BuildInitialTelemetry();

        await _hubContext.Clients.All.ConnectionStatusChanged("connected", DateTimeOffset.UtcNow);
        await _hubContext.Clients.All.MapUpdated(LatestMapSnapshot);

        while (!stoppingToken.IsCancellationRequested)
        {
            LastRobotMessageAt = DateTimeOffset.UtcNow;
            LatestTelemetry = BuildNextTelemetry(LatestTelemetry!);

            await _hubContext.Clients.All.TelemetryUpdated(LatestTelemetry);
            await Task.Delay(1000, stoppingToken);
        }
    }

    public async Task ReachPointAsync(string pointName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pointName);

        LatestTelemetry = LatestTelemetry with
        {
            State = "navigating",
            Status = "navigating"
        };

        await _hubContext.Clients.All.TelemetryUpdated(LatestTelemetry);
        _logger.LogInformation("[MOCK] Reach point command accepted: {PointName}", pointName);
    }

    public async Task ChargeAsync(CancellationToken cancellationToken = default)
    {
        LatestTelemetry = LatestTelemetry with
        {
            State = "charging",
            Status = "charging"
        };

        await _hubContext.Clients.All.TelemetryUpdated(LatestTelemetry);
        _logger.LogInformation("[MOCK] Charge command accepted");
    }

    public Task<RobotMapSnapshot> DownloadMapAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        if (forceRefresh || LatestMapSnapshot is null)
        {
            LatestMapSnapshot = BuildDefaultMapSnapshot();
        }

        return Task.FromResult(LatestMapSnapshot);
    }

    private RobotTelemetry BuildInitialTelemetry() => new()
    {
        Type = "status",
        Battery = 86,
        X = 2.0,
        Y = 1.8,
        Theta = 0.1,
        State = "idle",
        Status = "idle",
        ErrorCode = 0,
        ErrorText = null
    };

    private RobotTelemetry BuildNextTelemetry(RobotTelemetry current)
    {
        var dx = (_random.NextDouble() - 0.5) * 0.12;
        var dy = (_random.NextDouble() - 0.5) * 0.12;
        var heading = current.Theta + (_random.NextDouble() - 0.5) * 0.08;

        var batteryDrop = _random.NextDouble() < 0.12 ? 1 : 0;
        var nextBattery = Math.Max(25, current.Battery - batteryDrop);

        var state = current.EffectiveState;
        if (state == "charging" && _random.NextDouble() < 0.2)
        {
            state = "idle";
        }

        return current with
        {
            X = Math.Clamp(current.X + dx, 0.2, 9.5),
            Y = Math.Clamp(current.Y + dy, 0.2, 5.5),
            Theta = heading,
            Battery = nextBattery,
            State = state,
            Status = state,
            ErrorCode = 0,
            ErrorText = null
        };
    }

    private static RobotMapSnapshot BuildDefaultMapSnapshot() => new()
    {
        Type = "map",
        Width = 960,
        Height = 540,
        Resolution = 0.02,
        OriginX = 0,
        OriginY = 0,
        ImageBase64 = "iVBORw0KGgoAAAANSUhEUgAAA+AAAAIcCAIAAADYuRu2AAAKSElEQVR4nO3WMQEAIAzAMMC/5+GAlx6Jgh7dM8sAAAAA4Nn5PgAA4K0MCAAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAEg2AAAAkQ0AAIBkAwAAINkAAABINgAAAJENAACAZAMAACDZAAAASDYAAACRDQAAgGQDAAAg2QAAAOfvAv7eFj9lJrFYAAAAAElFTkSuQmCC"
    };
}
