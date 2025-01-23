using System.Collections.Generic;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Integration.Tests.Run;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests;

public class BuiltInChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("BuiltIn", $"{_.ExecutionMemory.GetValueOrDefault("Compiled")} plus BuiltInValue"))).AsTask();
    }
}