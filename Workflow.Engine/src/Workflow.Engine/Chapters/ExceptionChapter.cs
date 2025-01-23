using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

internal class ExceptionChapter<T> : IExceptionChapter<T> where T : new()
{
    public Task<Either<Error, T>> Forward(T context, Exception ex)
        => Either<Error, T>.Left(ex.ToError().WithContext(context)).AsTask();
}