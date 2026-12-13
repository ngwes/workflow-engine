using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

internal class IntroductionDecoratorChapter<T>(
    IChapter<T> decorated,
    Func<T, Task<Either<Error, T>>> introduction) : IChapter<T> where T : new()
{
    public Task<Either<Error, T>> Forward(T context)
        => SafeExecution.Step(introduction, context)
        .BindAsync(updated => SafeExecution.Step(decorated.Forward, updated));
}
