using BigDog.Contracts;
using BigDog.Gateway.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace BigDog.Gateway.Robotics;

public sealed class MockRobotService : BackgroundService, IRobotCommandService, IRobotStateProvider
{
    private const double MapResolution = 0.01;
    private const int MapWidth = 1200;
    private const int MapHeight = 700;

    private readonly IHubContext<RobotHub, IRobotHubClient> _hubContext;
    private readonly ILogger<MockRobotService> _logger;
    private readonly SemaphoreSlim _movementLock = new(1, 1);
    private readonly Dictionary<string, (double X, double Y)> _namedPoints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PACKING_LINQUAN"] = (2.0, 3.5),
        ["PACKING_ZETA2"] = (4.1, 3.5),
        ["PACKING_ZETA1"] = (6.2, 3.5),
        ["PACKING_OMEGA"] = (8.3, 3.5),
        ["WAREHOUSE"] = (16.5, 3.5),
        ["SOUS_TRAITANCE_SATELLITE"] = (16.5, 3.5),
        ["CHARGING_STATION"] = (2.0, 5.7)
    };

    private string? _activeDestinationName;
    private (double X, double Y)? _activeTarget;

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
            LatestTelemetry = await BuildNextTelemetryAsync(LatestTelemetry!, stoppingToken);

            await _hubContext.Clients.All.TelemetryUpdated(LatestTelemetry);
            await Task.Delay(1000, stoppingToken);
        }
    }

    public async Task ReachPointAsync(string pointName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pointName);

        if (!_namedPoints.TryGetValue(pointName, out var target))
        {
            throw new InvalidOperationException($"Unknown destination point '{pointName}'.");
        }

        await _movementLock.WaitAsync(cancellationToken);
        try
        {
            _activeTarget = target;
            _activeDestinationName = pointName;
        }
        finally
        {
            _movementLock.Release();
        }

        var current = LatestTelemetry ?? BuildInitialTelemetry();
        LatestTelemetry = current with
        {
            State = "navigating",
            Status = "navigating"
        };

        await _hubContext.Clients.All.TelemetryUpdated(LatestTelemetry);
        _logger.LogInformation("[MOCK] Reach point command accepted: {PointName}", pointName);
    }

    public async Task ChargeAsync(CancellationToken cancellationToken = default)
    {
        await _movementLock.WaitAsync(cancellationToken);
        try
        {
            _activeTarget = _namedPoints["CHARGING_STATION"];
            _activeDestinationName = "CHARGING_STATION";
        }
        finally
        {
            _movementLock.Release();
        }

        var current = LatestTelemetry ?? BuildInitialTelemetry();
        LatestTelemetry = current with
        {
            State = "navigating",
            Status = "navigating"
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
        Y = 5.7,
        Theta = 0.1,
        State = "idle",
        Status = "idle",
        ErrorCode = 0,
        ErrorText = null
    };

    private async Task<RobotTelemetry> BuildNextTelemetryAsync(RobotTelemetry current, CancellationToken cancellationToken)
    {
        await _movementLock.WaitAsync(cancellationToken);
        try
        {
            if (_activeTarget is null)
            {
                return current with
                {
                    State = "idle",
                    Status = "idle"
                };
            }

            var target = _activeTarget.Value;
            var dx = target.X - current.X;
            var dy = target.Y - current.Y;
            var distance = Math.Sqrt((dx * dx) + (dy * dy));

            if (distance <= 0.08)
            {
                _activeTarget = null;

                var arrivedState = string.Equals(_activeDestinationName, "CHARGING_STATION", StringComparison.OrdinalIgnoreCase)
                    ? "charging"
                    : "idle";

                return current with
                {
                    X = target.X,
                    Y = target.Y,
                    Theta = Math.Atan2(dy, dx),
                    State = arrivedState,
                    Status = arrivedState,
                    Battery = Math.Clamp(current.Battery + (arrivedState == "charging" ? 2 : 0), 20, 100),
                    ErrorCode = 0,
                    ErrorText = null
                };
            }

            const double speedPerTick = 0.55;
            var step = Math.Min(speedPerTick, distance);
            var unitX = dx / distance;
            var unitY = dy / distance;

            return current with
            {
                X = Math.Clamp(current.X + (unitX * step), 0.2, 19.0),
                Y = Math.Clamp(current.Y + (unitY * step), 0.2, 6.8),
                Theta = Math.Atan2(dy, dx),
                State = "navigating",
                Status = "navigating",
                Battery = Math.Max(20, current.Battery - 1),
                ErrorCode = 0,
                ErrorText = null
            };
        }
        finally
        {
            _movementLock.Release();
        }
    }

    private static RobotMapSnapshot BuildDefaultMapSnapshot() => new()
    {
        Type = "map",
        Width = MapWidth,
        Height = MapHeight,
        Resolution = MapResolution,
        OriginX = 0,
        OriginY = 0,
        ImageBase64 = null
    };
}
