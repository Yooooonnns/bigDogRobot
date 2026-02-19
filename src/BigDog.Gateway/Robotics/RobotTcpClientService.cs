using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using BigDog.Contracts;
using BigDog.Gateway.Hubs;
using BigDog.Gateway.Options;
using BigDog.Gateway.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace BigDog.Gateway.Robotics;

public sealed class RobotTcpClientService : BackgroundService, IRobotCommandService, IRobotStateProvider
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger<RobotTcpClientService> _logger;
    private readonly IHubContext<RobotHub, IRobotHubClient> _hubContext;
    private readonly IOptionsMonitor<RobotConnectionOptions> _optionsMonitor;
    private readonly IErrorCatalogService _errorCatalogService;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private TcpClient? _client;
    private NetworkStream? _networkStream;
    private TaskCompletionSource<RobotMapSnapshot>? _mapDownloadWaiter;
    private int? _lastBroadcastErrorCode;

    public RobotTcpClientService(
        ILogger<RobotTcpClientService> logger,
        IHubContext<RobotHub, IRobotHubClient> hubContext,
        IOptionsMonitor<RobotConnectionOptions> optionsMonitor,
        IErrorCatalogService errorCatalogService)
    {
        _logger = logger;
        _hubContext = hubContext;
        _optionsMonitor = optionsMonitor;
        _errorCatalogService = errorCatalogService;
    }

    public bool IsConnected => _client?.Connected == true && _networkStream is not null;

    public DateTimeOffset? LastRobotMessageAt { get; private set; }

    public RobotTelemetry? LatestTelemetry { get; private set; }

    public RobotMapSnapshot? LatestMapSnapshot { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _optionsMonitor.CurrentValue;
            var hostCandidates = ResolveHostCandidates(options);

            try
            {
                if (!await TryConnectAsync(hostCandidates, options.Port, stoppingToken))
                {
                    throw new InvalidOperationException($"Unable to connect to any configured robot host on port {options.Port}.");
                }

                if (_networkStream is null)
                {
                    throw new InvalidOperationException("Connected robot stream is unavailable.");
                }

                await _hubContext.Clients.All.ConnectionStatusChanged("connected", DateTimeOffset.UtcNow);
                await TryWarmupMapAsync(stoppingToken);

                await RunSessionAsync(_networkStream, options, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Robot connection loop failed");
                await _hubContext.Clients.All.RobotError($"Connection error: {ex.Message}");
            }
            finally
            {
                CleanupConnection();
                _mapDownloadWaiter?.TrySetException(new InvalidOperationException("Robot disconnected before map download completed."));
                _mapDownloadWaiter = null;
                _lastBroadcastErrorCode = null;
                await _hubContext.Clients.All.ConnectionStatusChanged("disconnected", DateTimeOffset.UtcNow);
            }

            await Task.Delay(TimeSpan.FromSeconds(options.ReconnectDelaySeconds), stoppingToken);
        }
    }

    private static List<string> ResolveHostCandidates(RobotConnectionOptions options)
    {
        var candidates = new List<string>();

        if (options.Hosts is not null)
        {
            foreach (var host in options.Hosts)
            {
                if (!string.IsNullOrWhiteSpace(host) && !candidates.Contains(host, StringComparer.OrdinalIgnoreCase))
                {
                    candidates.Add(host);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(options.Host) && !candidates.Contains(options.Host, StringComparer.OrdinalIgnoreCase))
        {
            candidates.Add(options.Host);
        }

        return candidates;
    }

    private async Task<bool> TryConnectAsync(IReadOnlyCollection<string> hostCandidates, int port, CancellationToken cancellationToken)
    {
        foreach (var host in hostCandidates)
        {
            try
            {
                _client = new TcpClient();
                _logger.LogInformation("Connecting to robot at {Host}:{Port}", host, port);
                await _client.ConnectAsync(host, port, cancellationToken);
                _networkStream = _client.GetStream();
                _logger.LogInformation("Connected to robot at {Host}:{Port}", host, port);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to connect to robot host {Host}:{Port}", host, port);
                CleanupConnection();
            }
        }

        return false;
    }

    public Task ReachPointAsync(string pointName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pointName);
        return SendCommandAsync(new RobotControlRequest("reach_point", pointName), cancellationToken);
    }

    public Task ChargeAsync(CancellationToken cancellationToken = default)
    {
        return SendCommandAsync(new RobotControlRequest("charge"), cancellationToken);
    }

    public async Task<RobotMapSnapshot> DownloadMapAsync(bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        if (!forceRefresh && LatestMapSnapshot is { HasImage: true } cachedMap)
        {
            return cachedMap;
        }

        var waiter = new TaskCompletionSource<RobotMapSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        _mapDownloadWaiter = waiter;

        await SendCommandAsync(new RobotControlRequest("download_map"), cancellationToken);

        try
        {
            return await waiter.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException("Map download request timed out.");
        }
        finally
        {
            if (ReferenceEquals(_mapDownloadWaiter, waiter))
            {
                _mapDownloadWaiter = null;
            }
        }
    }

    private async Task RunSessionAsync(NetworkStream stream, RobotConnectionOptions options, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        var nextPollAt = DateTimeOffset.UtcNow;
        var nextHeartbeatAt = DateTimeOffset.UtcNow;

        while (!cancellationToken.IsCancellationRequested && _client?.Connected == true)
        {
            var now = DateTimeOffset.UtcNow;

            if (now >= nextPollAt)
            {
                await SendCommandAsync(new RobotControlRequest("get_state"), cancellationToken);
                nextPollAt = now.AddMilliseconds(options.PollIntervalMs);
            }

            if (now >= nextHeartbeatAt)
            {
                await SendCommandAsync(new RobotControlRequest("ping"), cancellationToken);
                nextHeartbeatAt = now.AddSeconds(options.HeartbeatIntervalSeconds);
            }

            if (stream.DataAvailable)
            {
                var payload = await reader.ReadLineAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(payload))
                {
                    continue;
                }

                LastRobotMessageAt = DateTimeOffset.UtcNow;
                await HandleIncomingPayloadAsync(payload);
                continue;
            }

            await Task.Delay(50, cancellationToken);
        }
    }

    private async Task HandleIncomingPayloadAsync(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var type = doc.RootElement.TryGetProperty("type", out var typeProperty)
                ? typeProperty.GetString()
                : null;

            if (string.Equals(type, "status", StringComparison.OrdinalIgnoreCase))
            {
                var telemetry = JsonSerializer.Deserialize<RobotTelemetry>(payload, SerializerOptions);
                if (telemetry is null)
                {
                    return;
                }

                var resolvedErrorText = _errorCatalogService.Resolve(telemetry.ErrorCode);
                telemetry = telemetry with { ErrorText = resolvedErrorText };

                LatestTelemetry = telemetry;
                await _hubContext.Clients.All.TelemetryUpdated(telemetry);

                if (telemetry.ErrorCode is > 0 && telemetry.ErrorCode != _lastBroadcastErrorCode)
                {
                    _lastBroadcastErrorCode = telemetry.ErrorCode;
                    await _hubContext.Clients.All.RobotError($"Error {telemetry.ErrorCode}: {telemetry.ErrorText}");
                }

                if (telemetry.ErrorCode is null or 0)
                {
                    _lastBroadcastErrorCode = null;
                }

                return;
            }

            var looksLikeMapPayload = string.Equals(type, "download_map", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "map", StringComparison.OrdinalIgnoreCase)
                || doc.RootElement.TryGetProperty("map_base64", out _)
                || doc.RootElement.TryGetProperty("image_base64", out _)
                || doc.RootElement.TryGetProperty("data", out _);

            if (looksLikeMapPayload)
            {
                var snapshot = JsonSerializer.Deserialize<RobotMapSnapshot>(payload, SerializerOptions);
                if (snapshot is not null)
                {
                    LatestMapSnapshot = snapshot;
                    _mapDownloadWaiter?.TrySetResult(snapshot);
                    await _hubContext.Clients.All.MapUpdated(snapshot);
                }

                return;
            }

            if (string.Equals(type, "error", StringComparison.OrdinalIgnoreCase))
            {
                await _hubContext.Clients.All.RobotError(payload);
            }
        }
        catch (JsonException)
        {
            _logger.LogDebug("Non-JSON payload from robot: {Payload}", payload);
        }
    }

    private async Task SendCommandAsync(RobotControlRequest command, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(command, SerializerOptions);
        var stream = _networkStream;

        if (_client?.Connected != true || stream is null)
        {
            throw new InvalidOperationException("Robot is not connected.");
        }

        var bytes = Encoding.UTF8.GetBytes($"{json}\n");

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private void CleanupConnection()
    {
        _networkStream?.Dispose();
        _networkStream = null;

        _client?.Dispose();
        _client = null;
    }

    private async Task TryWarmupMapAsync(CancellationToken cancellationToken)
    {
        try
        {
            await DownloadMapAsync(forceRefresh: false, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "Map warmup skipped on this connection cycle");
        }
    }
}
