using System.Text.Json.Serialization;

namespace BigDog.Contracts;

public sealed record RobotTelemetry
{
	[JsonPropertyName("type")]
	public string Type { get; init; } = "status";

	[JsonPropertyName("battery")]
	public int Battery { get; init; }

	[JsonPropertyName("x")]
	public double X { get; init; }

	[JsonPropertyName("y")]
	public double Y { get; init; }

	[JsonPropertyName("theta")]
	public double Theta { get; init; }

	[JsonPropertyName("state")]
	public string? State { get; init; }

	[JsonPropertyName("status")]
	public string? Status { get; init; }

	[JsonPropertyName("error_code")]
	public int? ErrorCode { get; init; }

	[JsonPropertyName("error_text")]
	public string? ErrorText { get; init; }

	[JsonIgnore]
	public string EffectiveState => string.IsNullOrWhiteSpace(State)
		? (Status ?? "unknown")
		: State;
}

public sealed record RobotControlRequest(string Type, string? Name = null);

public sealed record WorkflowMachineState
{
	[JsonPropertyName("machine_id")]
	public string MachineId { get; init; } = string.Empty;

	[JsonPropertyName("packing_point")]
	public string PackingPoint { get; init; } = string.Empty;

	[JsonPropertyName("delivery_point")]
	public string DeliveryPoint { get; init; } = "WAREHOUSE";

	[JsonPropertyName("checklist_completed")]
	public bool ChecklistCompleted { get; init; }

	[JsonPropertyName("workflow_status")]
	public string WorkflowStatus { get; init; } = "waiting_checklist";

	[JsonPropertyName("current_operator_id")]
	public string? CurrentOperatorId { get; init; }

	[JsonPropertyName("last_updated_utc")]
	public DateTimeOffset LastUpdatedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record WorkflowEvent
{
	[JsonPropertyName("timestamp_utc")]
	public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;

	[JsonPropertyName("machine_id")]
	public string? MachineId { get; init; }

	[JsonPropertyName("action")]
	public string Action { get; init; } = string.Empty;

	[JsonPropertyName("status")]
	public string Status { get; init; } = string.Empty;

	[JsonPropertyName("details")]
	public string? Details { get; init; }
}

public sealed record RobotMapSnapshot
{
	[JsonPropertyName("type")]
	public string Type { get; init; } = "map";

	[JsonPropertyName("image_base64")]
	public string? ImageBase64 { get; init; }

	[JsonPropertyName("map_base64")]
	public string? MapBase64 { get; init; }

	[JsonPropertyName("data")]
	public string? Data { get; init; }

	[JsonPropertyName("resolution")]
	public double Resolution { get; init; }

	[JsonPropertyName("origin_x")]
	public double OriginX { get; init; }

	[JsonPropertyName("origin_y")]
	public double OriginY { get; init; }

	[JsonPropertyName("width")]
	public int Width { get; init; }

	[JsonPropertyName("height")]
	public int Height { get; init; }

	[JsonIgnore]
	public string? EffectiveImageBase64
		=> FirstNonEmpty(ImageBase64, MapBase64, Data);

	[JsonIgnore]
	public bool HasImage => !string.IsNullOrWhiteSpace(EffectiveImageBase64);

	private static string? FirstNonEmpty(params string?[] candidates)
	{
		foreach (var candidate in candidates)
		{
			if (!string.IsNullOrWhiteSpace(candidate))
			{
				return candidate;
			}
		}

		return null;
	}
}

public interface IRobotHubClient
{
	Task TelemetryUpdated(RobotTelemetry telemetry);
	Task MapUpdated(RobotMapSnapshot snapshot);
	Task ConnectionStatusChanged(string status, DateTimeOffset timestamp);
	Task RobotError(string message);
}
