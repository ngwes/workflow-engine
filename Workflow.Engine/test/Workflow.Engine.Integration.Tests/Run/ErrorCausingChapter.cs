using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests.Run;

public class ErrorCausingChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Left(Error.WithCode("error-from-chapter").WithMessage("Error from chapter")).AsTask();
    }
}