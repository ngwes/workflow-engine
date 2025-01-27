using Microsoft.Extensions.DependencyInjection;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.Run;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.Extensions.Initialization;

public static class InitiliazationExtensions
{
    public static IServiceCollection AddWorkflowEngine<T>(
        this IServiceCollection services) where T : new()
        => services
        .AddSingleton<ICompiler, Compiler>()
        .AddSingleton<IChaptersProvider<T>, ChaptersProvider<T>>()
        .AddSingleton<IRunner<T>, Runner<T>>();

    public static IServiceCollection AddFileScopedWorkflowEngine<T>(
        this IServiceCollection services) where T : new()
        => services
        .AddWorkflowEngine<T>()
        .AddFilePlotProvider()
        .AddFileSourceCodeProvider();

    public static IServiceCollection AddCustomScopedWorkflowEngine<T>(
        this IServiceCollection services,
        IPlotProvider plotProvider,
        ISourceCodeProvider sourceCodeProvider) where T : new()
        => services
        .AddSingleton<ICompiler, Compiler>()
        .AddSingleton<IChaptersProvider<T>, ChaptersProvider<T>>()
        .AddSingleton<IRunner<T>, Runner<T>>()
        .AddCustomPlotProvider(plotProvider)
        .AddCustomSourceCodeProvider(sourceCodeProvider);

    public static IServiceCollection AddFileSourceCodeProvider(
        this IServiceCollection services)
        => services
        .AddSingleton<ISourceCodeProvider, FileSourceCodeProvider>();

    public static IServiceCollection AddFilePlotProvider(
        this IServiceCollection services)
        => services
        .AddSingleton<IPlotProvider, FilePlotProvider>();

    public static IServiceCollection AddCustomSourceCodeProvider(
        this IServiceCollection services,
        ISourceCodeProvider sourceCodeProvider)
        => services
        .AddSingleton(sourceCodeProvider);

    public static IServiceCollection AddCustomPlotProvider(
        this IServiceCollection services,
        IPlotProvider plotProvider)
        => services
        .AddSingleton(plotProvider);
}