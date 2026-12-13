using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests.Run.Chapters;

public class AfterErrorChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("After", "AfterValue"))).AsTask();
    }
}
