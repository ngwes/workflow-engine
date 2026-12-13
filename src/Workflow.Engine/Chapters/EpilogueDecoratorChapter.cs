using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

internal class EpilogueDecoratorChapter<T>(IChapter<T> decorated,
    Func<T, Task<Either<Error, T>>> epilogue) : IChapter<T> where T : new()
{
    public Task<Either<Error, T>> Forward(T context)
        => SafeExecution.Step(decorated.Forward, context)
        .BindAsync(updated => SafeExecution.Step(epilogue, updated));
}
