using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;

namespace Workflow.Engine.ChaptersProvider;

public class ChaptersProviderEnricher<T>(
    IChaptersProvider<T> chaptersProvider,
    IChaptersEnricher<T> chaptersEnricher) : IChaptersProvider<T> where T : new()
{
    public Task<Either<Error, LoadedChapters<T>>> Get(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths)
        => SafeExecution.TryAsync(() => chaptersProvider.Get(plotPath,
                                                             builtInChapters,
                                                             externalTypes,
                                                             sourceCodePaths)
        .MapAsync(Enrich));

    private LoadedChapters<T> Enrich(LoadedChapters<T> set)
    {
        try
        {
            return new LoadedChapters<T>(chaptersEnricher.Enrich(set.Chapters), owner: set);
        }
        catch
        {
            set.Dispose();
            throw;
        }
    }
}