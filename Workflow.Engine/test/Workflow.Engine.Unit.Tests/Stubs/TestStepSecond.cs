using PipelineFp.Steps;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Models;

namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

public class TestStepSecond : IAsyncStep<Error, ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.ExecutionMemory.Add("Second", "SecondValue"))).AsTask();
    }
}