using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using System.IO.Abstractions;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Extensions.Initialization;
using Workflow.Engine.Extensions.Unit.Tests.Mocks;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.Run;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.Extensions.Unit.Tests.Initialization;

internal class InitializationExtensionsTests
{
    private IServiceCollection _sut;

    [SetUp]
    public void Setup()
    {
        _sut = new ServiceCollection();
    }

    [Test]
    public void AddWorkflowEngine_AddJustCompiler_AndChaptersProvider_AndRunner()
    {
        Should.NotThrow(() =>
        {
            _sut.AddWorkflowEngine<TestContext>();
            _sut.AddSingleton<IPlotProvider, PlotProviderMock>();
            _sut.AddSingleton<ISourceCodeProvider, SourceCodeProviderMock>();

            var serviceProvider = _sut.BuildServiceProvider();

            _ = serviceProvider.GetRequiredService<IRunner<TestContext>>();
            _ = serviceProvider.GetRequiredService<ICompiler>();
            _ = serviceProvider.GetRequiredService<IChaptersProvider<TestContext>>();
        });
    }

    [Test]
    public void AddFileScopedWorkflowEngine_AddJustCompiler_AndChaptersProvider_AndRunner_AndFilePlotProvider_AndFileSourceCodeProvider()
    {
        Should.NotThrow(() =>
        {
            _sut.AddFileScopedWorkflowEngine<TestContext>();
            _sut.AddSingleton<IFileSystem, FileSystem>();

            var serviceProvider = _sut.BuildServiceProvider();

            _ = serviceProvider.GetRequiredService<IRunner<TestContext>>();
            _ = serviceProvider.GetRequiredService<ICompiler>();
            _ = serviceProvider.GetRequiredService<IChaptersProvider<TestContext>>();
            var filePlotProvider = serviceProvider.GetRequiredService<IPlotProvider>();
            var fileSourceCodeProvider = serviceProvider.GetRequiredService<ISourceCodeProvider>();

            filePlotProvider.GetType().Name.ShouldBe("FilePlotProvider");
            fileSourceCodeProvider.GetType().Name.ShouldBe("FileSourceCodeProvider");
        });
    }

    [Test]
    public void AddCustomScopedWorkflowEngine_AddJustCompiler_AndChaptersProvider_AndRunner_WithMocksProviders()
    {
        Should.NotThrow(() =>
        {
            _sut.AddCustomScopedWorkflowEngine<TestContext>(
                PlotProviderMock.PlotProvider,
                SourceCodeProviderMock.SourceCodeProvider);

            var serviceProvider = _sut.BuildServiceProvider();

            _ = serviceProvider.GetRequiredService<IRunner<TestContext>>();
            _ = serviceProvider.GetRequiredService<ICompiler>();
            _ = serviceProvider.GetRequiredService<IChaptersProvider<TestContext>>();
            _ = serviceProvider.GetRequiredService<IPlotProvider>();
            _ = serviceProvider.GetRequiredService<ISourceCodeProvider>();

        });
    }

    private class TestContext { }
}
