using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.IO.Abstractions;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.Run;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.Extensions.Initialization;

public static class InitializationExtensions
{
    public static IServiceCollection AddWorkflowEngine<T>(
        this IServiceCollection services) where T : new()
    {
        services.TryAddSingleton<ICompiler, Compiler>();
        services.TryAddSingleton<IFileSystem, FileSystem>();
        services.TryAddSingleton<IChaptersProvider<T>, ChaptersProvider<T>>();
        services.TryAddSingleton<IRunner<T>, Runner<T>>();
        return services;
    }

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
        .AddWorkflowEngine<T>()
        .AddCustomPlotProvider(plotProvider)
        .AddCustomSourceCodeProvider(sourceCodeProvider);

    public static IServiceCollection AddFileSourceCodeProvider(
        this IServiceCollection services)
    {
        services.TryAddSingleton<ISourceCodeProvider, FileSourceCodeProvider>();
        return services;
    }

    public static IServiceCollection AddFilePlotProvider(
        this IServiceCollection services)
    {
        services.TryAddSingleton<IPlotProvider, FilePlotProvider>();
        return services;
    }

    public static IServiceCollection AddCustomSourceCodeProvider(
        this IServiceCollection services,
        ISourceCodeProvider sourceCodeProvider)
        => services
        .RemoveAll<ISourceCodeProvider>()
        .AddSingleton(sourceCodeProvider);

    public static IServiceCollection AddCustomPlotProvider(
        this IServiceCollection services,
        IPlotProvider plotProvider)
        => services
        .RemoveAll<IPlotProvider>()
        .AddSingleton(plotProvider);
}