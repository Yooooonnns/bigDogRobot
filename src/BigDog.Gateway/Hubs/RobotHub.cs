using BigDog.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace BigDog.Gateway.Hubs;

public sealed class RobotHub : Hub<IRobotHubClient>
{
}
