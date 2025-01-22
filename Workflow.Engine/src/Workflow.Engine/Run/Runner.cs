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
    IPlotProvider plotProvider,
    ISourceCodeProvider sourceCodeProvider,
    ICompiler compiler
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
        => await Pipeline<RunnerContex<T>>
        .Given(new RunnerContex<T>()
        {
            BuiltInChapters = builtInChapters,
            PlotPath = plotPath,
            SourceCodePaths = sourceCodePaths,
            ExternalTypes = externalTypes
        })
        .Flow(new List<Union<Func<RunnerContex<T>, Task<Either<Error, RunnerContex<T>>>>, IConditionalAsyncStep<Error, RunnerContex<T>>, IAsyncStep<Error, RunnerContex<T>>>>
        {
            SourceCodeRetrieving,
            PlotRetrieving,
            Compilation,
            ChaptersRetrieving
        })
        .BindAsync(_ => Pipeline<T>
                       .Given(new T())
                       .Flow(_.CompiledChapters,
                            [new ErrorChapter<T>()],
                            [new ExceptionChapter<T>()]));

    private Func<RunnerContex<T>, Task<Either<Error, RunnerContex<T>>>> SourceCodeRetrieving
        => context => sourceCodeProvider.Get(context.SourceCodePaths)
                                        .MapAsync(_ => context.Tee(__ => __.SourceCodes = _));

    private Func<RunnerContex<T>, Task<Either<Error, RunnerContex<T>>>> PlotRetrieving
        => context => plotProvider.Get(context.PlotPath)
                                  .MapAsync(_ => context.Tee(__ => __.Plot = _));

    private Func<RunnerContex<T>, Task<Either<Error, RunnerContex<T>>>> Compilation
        => context => compiler.Compile(context.SourceCodes, context.ExternalTypes.ToMetadataReferences())
                              .Map(_ => context.Tee(__ => __.Assembly = _))
                              .AsTask();

    private static Func<RunnerContex<T>, Task<Either<Error, RunnerContex<T>>>> ChaptersRetrieving
        => context => context.Assembly
                             .ExportedTypes
                             .Where(x => typeof(IChapter<T>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                             .Select(Activator.CreateInstance)
                             .Cast<IChapter<T>>()
                             .Union(context.BuiltInChapters)
                             .Where(x => context.Plot.Chapters.Contains(x.GetType().Name))
                             .OrderBy(x => Array.IndexOf(context.Plot.Chapters, x.GetType().Name))
                             .ToArray()
                             .Map(_ => context.Tee(__ => __.CompiledChapters = _))
                             .Map(_ => Either<Error, RunnerContex<T>>.Right(_))
                             .AsTask();
}