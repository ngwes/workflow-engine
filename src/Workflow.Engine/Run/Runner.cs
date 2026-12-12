using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Extensions;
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
        => await SafeExecution.TryAsync(async () =>
        {
            var chapters = await chaptersProvider.Get(plotPath, builtInChapters, externalTypes, sourceCodePaths);

            if (chapters.IsLeft)
            {
                return Either<Error, T>.Left(chapters.UnwrapLeft());
            }

            using var loaded = chapters.Unwrap();

            var current = new T();

            foreach (var chapter in loaded.Chapters)
            {
                try
                {
                    var result = await chapter.Forward(current);

                    if (result.IsLeft)
                    {
                        var error = result.UnwrapLeft();
                        return Either<Error, T>.Left(error.Context is null ? error.WithContext(current) : error);
                    }

                    current = result.Unwrap();
                }
                catch (Exception ex)
                {
                    return Either<Error, T>.Left(ex.ToError().WithContext(current));
                }
            }

            return Either<Error, T>.Right(current);
        });
}