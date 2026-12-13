using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests.Run.Chapters;

public class FailingCounterChapter : IChapter<CounterStruct>
{
    public Task<Either<Error, CounterStruct>> Forward(CounterStruct context)
    {
        return Either<Error, CounterStruct>.Left(Error.WithCode("failing-counter")).AsTask();
    }
}
