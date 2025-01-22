using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

internal class ErrorChapter<T> : IErrorChapter<T> where T : new()
{

    public Task<Either<Error, T>> Forward(T context, Error error)
        => Either<Error, T>.Left(error.WithContext(context)).AsTask();
}