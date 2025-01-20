using PipelineFp.Pipelines;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Compilation;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.SourceCodeProvider;
using RunnerSteps = TinyFp.Union<System.Func<Workflow.Engine.Run.RunnerContex, System.Threading.Tasks.Task<TinyFp.Either<Workflow.Engine.Models.Error, Workflow.Engine.Run.RunnerContex>>>, PipelineFp.Steps.IConditionalAsyncStep<Workflow.Engine.Models.Error, Workflow.Engine.Run.RunnerContex>, PipelineFp.Steps.IAsyncStep<Workflow.Engine.Models.Error, Workflow.Engine.Run.RunnerContex>>;

namespace Workflow.Engine.Run;

public interface IRunner
{
    public Task<Either<Error, ExecutionContext>> Act(
      string plotPath,
      IChapter[] builtInChapters,
      params string[] sourceCodePaths);

    public Task<Either<Error, ExecutionContext>> Act(
        string plotPath,
        params string[] sourceCodePaths);
}

public class Runner(
    IPlotProvider plotProvider,
    ISourceCodeProvider sourceCodeProvider,
    ICompiler compiler
    ) : IRunner
{
    public async Task<Either<Error, ExecutionContext>> Act(
        string plotPath,
        IChapter[] builtInChapters,
        params string[] sourceCodePaths)
        => await InternalAct(plotPath, builtInChapters, sourceCodePaths);

    public async Task<Either<Error, ExecutionContext>> Act(
        string plotPath,
        params string[] sourceCodePaths)
        => await InternalAct(plotPath, [], sourceCodePaths);

    private async Task<Either<Error, ExecutionContext>> InternalAct(
        string plotPath,
        IChapter[] builtInChapters,
        string[] sourceCodePaths)
        => await Pipeline<RunnerContex>
        .Given(new RunnerContex()
        {
            BuiltInChapters = builtInChapters,
            PlotPath = plotPath,
            SourceCodePaths = sourceCodePaths
        })
        .Flow(new List<RunnerSteps>
        {
            SourceCodeRetrieving,
            PlotRetrieving,
            Compilation,
            ChaptersRetrieving
        }, [], [])
        .BindAsync(_ => Pipeline<ExecutionContext>
                       .Given(new ExecutionContext())
                       .Flow(_.Steps));

    private Func<RunnerContex, Task<Either<Error, RunnerContex>>> SourceCodeRetrieving
        => context => sourceCodeProvider.Get(context.SourceCodePaths)
                                        .MapAsync(_ => context.Tee(__ => __.SourceCodes = _));

    private Func<RunnerContex, Task<Either<Error, RunnerContex>>> PlotRetrieving
        => context => plotProvider.Get(context.PlotPath)
                                  .MapAsync(_ => context.Tee(__ => __.Plot = _));

    private Func<RunnerContex, Task<Either<Error, RunnerContex>>> Compilation
        => context => compiler.Compile(context.SourceCodes)
                              .Map(_ => context.Tee(__ => __.Assembly = _))
                              .AsTask();

    private static Func<RunnerContex, Task<Either<Error, RunnerContex>>> ChaptersRetrieving
        => context => context.Assembly
                             .ExportedTypes
                             .Where(x => typeof(IChapter).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                             .Select(Activator.CreateInstance)
                             .Cast<IChapter>()
                             .Union(context.BuiltInChapters)
                             .OrderBy(x => Array.IndexOf(context.Plot.Chapters, x.GetType().Name))
                             .ToArray()
                             .Map(_ => context.Tee(__ => __.Steps = _))
                             .Map(_ => Either<Error, RunnerContex>.Right(_))
                             .AsTask();
}