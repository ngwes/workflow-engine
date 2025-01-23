using PipelineFp.Pipelines;
using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Models;

namespace Workflow.Engine.Run;

public interface IRunner<T> where T : new()
{
    public Task<Either<Error, T>> Run(
      string plotPath,
      IChapter<T>[] builtInChapters,
      Type[] externalTypes,
      params string[] sourceCodePaths);

    public Task<Either<Error, T>> Run(
        string plotPath,
        Type[] externalTypes,
        params string[] sourceCodePaths);
}

public class Runner<T>(
    IChaptersProvider<T> chaptersProvider
    ) : IRunner<T> where T : new()
{
    public async Task<Either<Error, T>> Run(
        string plotPath,
        Type[] externalTypes,
        params string[] sourceCodePaths)
        => await Run(plotPath, [], externalTypes, sourceCodePaths);

    public async Task<Either<Error, T>> Run(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths)
        => await chaptersProvider.Get(plotPath, builtInChapters, externalTypes, sourceCodePaths)
        .BindAsync(_ => Pipeline<T>
                       .Given(new T())
                       .Flow(_,
                            [new ErrorChapter<T>()],
                            [new ExceptionChapter<T>()]));
}