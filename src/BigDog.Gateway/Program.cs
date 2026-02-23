using BigDog.Contracts;
using BigDog.Gateway.Hubs;
using BigDog.Gateway.Options;
using BigDog.Gateway.Persistence;
using BigDog.Gateway.Robotics;
using BigDog.Gateway.Services;
using BigDog.Gateway.Workflow;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RobotConnectionOptions>(builder.Configuration.GetSection(RobotConnectionOptions.SectionName));
builder.Services.AddSignalR();
builder.Services.AddSingleton<IErrorCatalogService, ErrorCatalogService>();
builder.Services.AddSingleton<IWorkflowService, WorkflowService>();
builder.Services.AddDbContextFactory<WorkflowDbContext>(options =>
{
	var connectionString = builder.Configuration.GetConnectionString("WorkflowDb") ?? "Data Source=bigdog-workflow.db";
	options.UseSqlite(connectionString);
});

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

using (var scope = app.Services.CreateScope())
{
	var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<WorkflowDbContext>>();
	using var dbContext = dbContextFactory.CreateDbContext();
	dbContext.Database.EnsureCreated();

	var hasCurrentOperatorIdColumn = dbContext.Database
		.SqlQueryRaw<int>("SELECT 1 FROM pragma_table_info('WorkflowMachines') WHERE name = 'CurrentOperatorId' LIMIT 1")
		.Any();

	if (!hasCurrentOperatorIdColumn)
	{
		dbContext.Database.ExecuteSqlRaw("ALTER TABLE WorkflowMachines ADD COLUMN CurrentOperatorId TEXT NULL;");
	}
}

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

app.MapGet("/api/workflow/machines/{machineId}", (string machineId, IWorkflowService workflowService) =>
{
	var state = workflowService.GetStates().FirstOrDefault(x => string.Equals(x.MachineId, machineId, StringComparison.OrdinalIgnoreCase));
	return state is null ? Results.NotFound(new { message = $"Machine '{machineId}' not found." }) : Results.Ok(state);
});

app.MapGet("/api/workflow/events", (int? limit, IWorkflowService workflowService) =>
	Results.Ok(workflowService.GetEvents(limit ?? 50)));

app.MapPost("/api/workflow/{machineId}/operator", async (string machineId, WorkflowActionRequest request, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	try
	{
		var state = await workflowService.UpdateCurrentOperatorAsync(machineId, request.OperatorId, cancellationToken);
		return Results.Ok(state);
	}
	catch (KeyNotFoundException ex)
	{
		return Results.NotFound(new { message = ex.Message });
	}
	catch (InvalidOperationException ex)
	{
		return Results.BadRequest(new { message = ex.Message });
	}
});

app.MapPost("/api/workflow/{machineId}/operator/clear", async (string machineId, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	try
	{
		var state = await workflowService.ClearCurrentOperatorAsync(machineId, cancellationToken);
		return Results.Ok(state);
	}
	catch (KeyNotFoundException ex)
	{
		return Results.NotFound(new { message = ex.Message });
	}
	catch (InvalidOperationException ex)
	{
		return Results.BadRequest(new { message = ex.Message });
	}
});

app.MapPost("/api/workflow/{machineId}/checklist/complete", async (string machineId, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	try
	{
		var state = await workflowService.CompleteChecklistAsync(machineId, cancellationToken);
		return Results.Ok(state);
	}
	catch (KeyNotFoundException ex)
	{
		return Results.NotFound(new { message = ex.Message });
	}
	catch (WorkflowConflictException ex)
	{
		return Results.Conflict(new { message = ex.Message });
	}
	catch (InvalidOperationException ex)
	{
		return Results.BadRequest(new { message = ex.Message });
	}
});

app.MapPost("/api/workflow/{machineId}/call-robot", async (string machineId, WorkflowActionRequest request, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	try
	{
		var state = await workflowService.CallRobotAsync(machineId, request.OperatorId, cancellationToken);
		return Results.Ok(state);
	}
	catch (KeyNotFoundException ex)
	{
		return Results.NotFound(new { message = ex.Message });
	}
	catch (WorkflowConflictException ex)
	{
		return Results.Conflict(new { message = ex.Message });
	}
	catch (InvalidOperationException ex)
	{
		return Results.BadRequest(new { message = ex.Message });
	}
});

app.MapPost("/api/workflow/{machineId}/advance", async (string machineId, WorkflowActionRequest request, IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	try
	{
		var state = await workflowService.AdvanceFromMachineAsync(machineId, request.OperatorId, request.BoxId, cancellationToken);
		return Results.Ok(state);
	}
	catch (KeyNotFoundException ex)
	{
		return Results.NotFound(new { message = ex.Message });
	}
	catch (WorkflowConflictException ex)
	{
		return Results.Conflict(new { message = ex.Message });
	}
	catch (InvalidOperationException ex)
	{
		return Results.BadRequest(new { message = ex.Message });
	}
});

app.MapPost("/api/workflow/reset", async (IWorkflowService workflowService, CancellationToken cancellationToken) =>
{
	var states = await workflowService.ResetAllAsync(cancellationToken);
	return Results.Ok(states);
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

public sealed record WorkflowActionRequest(string OperatorId, string? BoxId = null);
