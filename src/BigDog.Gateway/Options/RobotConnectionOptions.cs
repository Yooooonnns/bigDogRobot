namespace BigDog.Gateway.Options;

public sealed class RobotConnectionOptions
{
    public const string SectionName = "RobotConnection";

    public string Host { get; set; } = "192.168.1.10";

    public List<string> Hosts { get; set; } = new();

    public int Port { get; set; } = 31001;

    public int PollIntervalMs { get; set; } = 500;

    public int HeartbeatIntervalSeconds { get; set; } = 3;

    public int ReconnectDelaySeconds { get; set; } = 5;
}
