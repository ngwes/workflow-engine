using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests.Run.Chapters;

public class IncrementChapterTwo : IChapter<CounterStruct>
{
    public Task<Either<Error, CounterStruct>> Forward(CounterStruct context)
    {
        return Either<Error, CounterStruct>.Right(new CounterStruct { N = context.N + 1 }).AsTask();
    }
}
