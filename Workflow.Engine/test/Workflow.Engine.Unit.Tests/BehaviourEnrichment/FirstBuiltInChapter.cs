using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;
using Workflow.Engine.Unit.Tests.Compilation;

namespace Workflow.Engine.Unit.Tests.BehaviourEnrichment;

public class FirstBuiltInChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("First", "FirstValue"))).AsTask();
    }
}