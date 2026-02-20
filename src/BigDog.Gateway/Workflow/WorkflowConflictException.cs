namespace BigDog.Gateway.Workflow;

public sealed class WorkflowConflictException : Exception
{
    public WorkflowConflictException(string message) : base(message)
    {
    }
}
