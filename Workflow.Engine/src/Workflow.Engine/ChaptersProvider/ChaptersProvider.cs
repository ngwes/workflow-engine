using PipelineFp.Pipelines;
using PipelineFp.Steps;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Compilation;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.ChaptersProvider;

public interface IChaptersProvider<T> where T : new()
{
    Task<Either<Error, IChapter<T>[]>> Get(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths);
}

public class ChaptersProvider<T>(
    IPlotProvider plotProvider,
    ISourceCodeProvider sourceCodeProvider,
    ICompiler compiler
    ) : IChaptersProvider<T> where T : new()
{
    public async Task<Either<Error, IChapter<T>[]>> Get(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths)
        => await Pipeline<ChaptersProviderContex<T>>
        .Given(new ChaptersProviderContex<T>()
        {
            BuiltInChapters = builtInChapters,
            PlotPath = plotPath,
            SourceCodePaths = sourceCodePaths,
            ExternalTypes = externalTypes
        })
        .Flow(new List<Union<Func<ChaptersProviderContex<T>, Task<Either<Error, ChaptersProviderContex<T>>>>, IConditionalAsyncStep<Error, ChaptersProviderContex<T>>, IAsyncStep<Error, ChaptersProviderContex<T>>>>
        {
            SourceCodeRetrieving,
            PlotRetrieving,
            Compilation,
            ChaptersRetrieving
        })
        .MapAsync(_ => _.RunnableChapters);

    private Func<ChaptersProviderContex<T>, Task<Either<Error, ChaptersProviderContex<T>>>> SourceCodeRetrieving
        => context => sourceCodeProvider.Get(context.SourceCodePaths)
                                        .MapAsync(_ => context.Tee(__ => __.SourceCodes = _));

    private Func<ChaptersProviderContex<T>, Task<Either<Error, ChaptersProviderContex<T>>>> PlotRetrieving
        => context => plotProvider.Get(context.PlotPath)
                                  .MapAsync(_ => context.Tee(__ => __.Plot = _));

    private Func<ChaptersProviderContex<T>, Task<Either<Error, ChaptersProviderContex<T>>>> Compilation
        => context => compiler.Compile(context.SourceCodes, context.ExternalTypes.ToMetadataReferences())
                              .Map(_ => context.Tee(__ => __.Assembly = _))
                              .AsTask();

    private static Func<ChaptersProviderContex<T>, Task<Either<Error, ChaptersProviderContex<T>>>> ChaptersRetrieving
        => context => context.Assembly
                             .ExportedTypes
                             .Where(x => typeof(IChapter<T>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                             .Select(Activator.CreateInstance)
                             .Cast<IChapter<T>>()
                             .Union(context.BuiltInChapters)
                             .Where(x => context.Plot.Chapters.Contains(x.GetType().Name))
                             .OrderBy(x => Array.IndexOf(context.Plot.Chapters, x.GetType().Name))
                             .ToArray()
                             .Map(_ => context.Tee(__ => __.RunnableChapters = _))
                             .Map(_ => Either<Error, ChaptersProviderContex<T>>.Right(_))
                             .AsTask();
}