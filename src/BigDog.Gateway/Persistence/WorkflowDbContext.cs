using Microsoft.EntityFrameworkCore;

namespace BigDog.Gateway.Persistence;

public sealed class WorkflowDbContext : DbContext
{
    public WorkflowDbContext(DbContextOptions<WorkflowDbContext> options) : base(options)
    {
    }

    public DbSet<WorkflowMachineEntity> WorkflowMachines => Set<WorkflowMachineEntity>();
    public DbSet<WorkflowEventEntity> WorkflowEvents => Set<WorkflowEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var machine = modelBuilder.Entity<WorkflowMachineEntity>();
        machine.HasKey(x => x.MachineId);
        machine.Property(x => x.MachineId).HasMaxLength(32).IsRequired();
        machine.Property(x => x.PackingPoint).HasMaxLength(64).IsRequired();
        machine.Property(x => x.DeliveryPoint).HasMaxLength(64).IsRequired();
        machine.Property(x => x.WorkflowStatus).HasMaxLength(64).IsRequired();
        machine.Property(x => x.CurrentOperatorId).HasMaxLength(64);

        var workflowEvent = modelBuilder.Entity<WorkflowEventEntity>();
        workflowEvent.HasKey(x => x.Id);
        workflowEvent.Property(x => x.Action).HasMaxLength(64).IsRequired();
        workflowEvent.Property(x => x.Status).HasMaxLength(64).IsRequired();
        workflowEvent.Property(x => x.MachineId).HasMaxLength(32);
        workflowEvent.HasIndex(x => x.TimestampUtc);
        workflowEvent.HasIndex(x => x.MachineId);
    }
}
