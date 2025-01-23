using System.Collections.Generic;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;
using Workflow.Engine.Unit.Tests.Compilation;

namespace Workflow.Engine.Unit.Tests.BehaviourEnrichment;

public class SecondBuiltInChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Second", $"{_.ExecutionMemory.GetValueOrDefault("First")} plus SecondValue"))).AsTask();
    }
}
