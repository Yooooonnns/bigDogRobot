namespace BigDog.Gateway.Options;

public sealed class DemoModeOptions
{
    public const string SectionName = "DemoMode";

    public bool Enabled { get; set; }

    public int TelemetryIntervalMs { get; set; } = 1000;
}
