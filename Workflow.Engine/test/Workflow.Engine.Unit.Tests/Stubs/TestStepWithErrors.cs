namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

public class TestStep : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("First", "FirstValue"))).AsTask();
    }
}