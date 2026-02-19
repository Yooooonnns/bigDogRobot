namespace BigDog.Gateway.Robotics;

using BigDog.Contracts;

public interface IRobotCommandService
{
    Task ReachPointAsync(string pointName, CancellationToken cancellationToken = default);
    Task ChargeAsync(CancellationToken cancellationToken = default);
    Task<RobotMapSnapshot> DownloadMapAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);
}
