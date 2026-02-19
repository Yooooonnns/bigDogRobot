using BigDog.Contracts;
using BigDog.Gateway.Hubs;
using BigDog.Gateway.Options;
using BigDog.Gateway.Robotics;
using BigDog.Gateway.Services;
using BigDog.Gateway.Workflow;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RobotConnectionOptions>(builder.Configuration.GetSection(RobotConnectionOptions.SectionName));
builder.Services.AddSignalR();
builder.Services.AddSingleton<IErrorCatalogService, ErrorCatalogService>();
builder.Services.AddSingleton<IWorkflowService, WorkflowService>();

var useMockMode = builder.Configuration.GetValue<bool>("RobotConnection:UseMockMode");
if (useMockMode)
{
	builder.Services.AddSingleton<MockRobotService>();
	builder.Services.AddHostedService(sp => sp.GetRequiredService<MockRobotService>());
	builder.Services.AddSingleton<IRobotCommandService>(sp => sp.GetRequiredService<MockRobotService>());
	builder.Services.AddSingleton<IRobotStateProvider>(sp => sp.GetRequiredService<MockRobotService>());
}
else
{
	builder.Services.AddSingleton<RobotTcpClientService>();
	builder.Services.AddHostedService(sp => sp.GetRequiredService<RobotTcpClientService>());
	builder.Services.AddSingleton<IRobotCommandService>(sp => sp.GetRequiredService<RobotTcpClientService>());
	builder.Services.AddSingleton<IRobotStateProvider>(sp => sp.GetRequiredService<RobotTcpClientService>());
}

var app = builder.Build();

app.MapGet("/", () => Results.Ok("BigDog Gateway is running"));

app.MapGet("/api/robot/health", (IRobotStateProvider robotService) => Results.Ok(new
{
	connected = robotService.IsConnected,
	lastSeenUtc = robotService.LastRobotMessageAt
}));

app.MapGet("/api/robot/telemetry/latest", (IRobotStateProvider robotService) =>
	robotService.LatestTelemetry is null
		? Results.NotFound()
		: Results.Ok(robotService.LatestTelemetry));

app.MapGet("/api/robot/map/latest", (IRobotStateProvider robotService) =>
	robotService.LatestMapSnapshot is null
		? Results.NotFound()
		: Results.Ok(robotService.LatestMapSnapshot));

app.MapGet("/api/robot/errors/catalog", (IErrorCatalogService errorCatalogService) => Results.Ok(errorCatalogService.GetAll()));

app.MapGet("/api/workflow/machines", (IWorkflowService workflowService) => Results.Ok(workflowService.GetStates()));

app.MapPost("/api/workflow/{machineId}/checklist/complete", async (string machineId, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	var state = await workflowService.CompleteChecklistAsync(machineId, cancellationToken);
	return Results.Ok(state);
});

app.MapPost("/api/workflow/{machineId}/call-robot", async (string machineId, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	var state = await workflowService.CallRobotAsync(machineId, cancellationToken);
	return Results.Ok(state);
});

app.MapPost("/api/workflow/{machineId}/deliver-warehouse", async (string machineId, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	var state = await workflowService.SendToWarehouseAsync(machineId, cancellationToken);
	return Results.Ok(state);
});

app.MapPost("/api/robot/commands/reach-point/{name}", async (string name, IRobotCommandService robotCommandService, CancellationToken cancellationToken) =>
{
	await robotCommandService.ReachPointAsync(name, cancellationToken);
	return Results.Accepted();
});

app.MapPost("/api/robot/commands/charge", async (IRobotCommandService robotCommandService, CancellationToken cancellationToken) =>
{
	await robotCommandService.ChargeAsync(cancellationToken);
	return Results.Accepted();
});

app.MapPost("/api/robot/commands/download-map", async (IRobotCommandService robotCommandService, CancellationToken cancellationToken) =>
{
	var mapSnapshot = await robotCommandService.DownloadMapAsync(forceRefresh: true, cancellationToken);
	return Results.Ok(mapSnapshot);
});

app.MapHub<RobotHub>("/hubs/robot");

app.Run();
