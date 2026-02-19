using BigDog.Contracts;

namespace BigDog.Gateway.Robotics;

public interface IRobotStateProvider
{
    bool IsConnected { get; }
    DateTimeOffset? LastRobotMessageAt { get; }
    RobotTelemetry? LatestTelemetry { get; }
    RobotMapSnapshot? LatestMapSnapshot { get; }
}
