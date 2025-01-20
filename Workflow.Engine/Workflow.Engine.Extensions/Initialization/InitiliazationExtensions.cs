using Microsoft.Extensions.DependencyInjection;
using Workflow.Engine.Compilation;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.Run;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.Extensions.Initialization;

public static class InitiliazationExtensions
{
    public static IServiceCollection AddWorkflowEngine(
        this IServiceCollection services)
        => services
        .AddSingleton<ICompiler, Compiler>()
        .AddSingleton<IRunner, Runner>();

    public static IServiceCollection AddFileScopedWorkflowEngine(
        this IServiceCollection services)
        => services
        .AddSingleton<ICompiler, Compiler>()
        .AddSingleton<IRunner, Runner>()
        .AddFilePlotProvider()
        .AddFileSourceCodeProvider();

    public static IServiceCollection AddCustomScopedWorkflowEngine(
        this IServiceCollection services,
        IPlotProvider plotProvider,
        ISourceCodeProvider sourceCodeProvider)
        => services
        .AddSingleton<ICompiler, Compiler>()
        .AddSingleton<IRunner, Runner>()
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