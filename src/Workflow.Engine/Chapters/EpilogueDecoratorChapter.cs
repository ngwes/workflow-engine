using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

internal class EpilogueDecoratorChapter<T>(IChapter<T> decorated,
    Func<T, Task<Either<Error, T>>> epilogue) : IChapter<T> where T : new()
{
    public Task<Either<Error, T>> Forward(T context)
        => decorated.Forward(context)
        .BindAsync(_ => epilogue(context));
}