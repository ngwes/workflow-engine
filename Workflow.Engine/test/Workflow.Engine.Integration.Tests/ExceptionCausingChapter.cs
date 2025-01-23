using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Integration.Tests.Run;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests;

public class ExceptionCausingChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        throw new Exception("Exception Message");
    }
}