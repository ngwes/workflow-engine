using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;
using Workflow.Engine.Unit.Tests.Compilation;

namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

public class TestStepSecond : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Second", "SecondValue"))).AsTask();
    }
}