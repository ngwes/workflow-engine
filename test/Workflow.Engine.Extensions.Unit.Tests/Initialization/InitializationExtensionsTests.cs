using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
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

    [Test]
    public void AddWorkflowEngine_WhenFileSystemAlreadyRegistered_KeepsIt()
    {
        var mock = Substitute.For<IFileSystem>();
        _sut.AddSingleton(mock);

        _sut.AddWorkflowEngine<TestContext>();

        var sp = _sut.BuildServiceProvider();
        sp.GetRequiredService<IFileSystem>().ShouldBeSameAs(mock);
    }

    [Test]
    public void AddFileScopedWorkflowEngine_ForTwoContexts_RegistersSharedServicesOnce()
    {
        _sut.AddFileScopedWorkflowEngine<TestContext>();
        _sut.AddFileScopedWorkflowEngine<OtherContext>();

        _sut.Count(d => d.ServiceType == typeof(ICompiler)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IPlotProvider)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IRunner<TestContext>)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IChaptersProvider<TestContext>)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IRunner<OtherContext>)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IChaptersProvider<OtherContext>)).ShouldBe(1);
    }

    [Test]
    public void AddCustomScopedWorkflowEngine_AfterFileScoped_CustomProvidersWin()
    {
        var customPlot = Substitute.For<IPlotProvider>();
        var customSourceCode = Substitute.For<ISourceCodeProvider>();
        _sut.AddFileScopedWorkflowEngine<TestContext>();

        _sut.AddCustomScopedWorkflowEngine<TestContext>(customPlot, customSourceCode);

        _sut.Count(d => d.ServiceType == typeof(IPlotProvider)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(ISourceCodeProvider)).ShouldBe(1);
        var sp = _sut.BuildServiceProvider();
        sp.GetRequiredService<IPlotProvider>().ShouldBeSameAs(customPlot);
        sp.GetRequiredService<ISourceCodeProvider>().ShouldBeSameAs(customSourceCode);
    }

    [Test]
    public void AddFileScopedWorkflowEngine_AfterCustomScoped_CustomProvidersAreKept()
    {
        var customPlot = Substitute.For<IPlotProvider>();
        var customSourceCode = Substitute.For<ISourceCodeProvider>();
        _sut.AddCustomScopedWorkflowEngine<TestContext>(customPlot, customSourceCode);

        _sut.AddFileScopedWorkflowEngine<TestContext>();

        _sut.Count(d => d.ServiceType == typeof(IPlotProvider)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(ISourceCodeProvider)).ShouldBe(1);
        var sp = _sut.BuildServiceProvider();
        sp.GetRequiredService<IPlotProvider>().ShouldBeSameAs(customPlot);
        sp.GetRequiredService<ISourceCodeProvider>().ShouldBeSameAs(customSourceCode);
    }

    [Test]
    public void AddFileScopedWorkflowEngine_WhenPerContextServicesAlreadyRegistered_KeepsThem()
    {
        var customChaptersProvider = Substitute.For<IChaptersProvider<SubstitutableContext>>();
        var customRunner = Substitute.For<IRunner<SubstitutableContext>>();
        _sut.AddSingleton(customChaptersProvider);
        _sut.AddSingleton(customRunner);

        _sut.AddFileScopedWorkflowEngine<SubstitutableContext>();

        _sut.Count(d => d.ServiceType == typeof(IChaptersProvider<SubstitutableContext>)).ShouldBe(1);
        _sut.Count(d => d.ServiceType == typeof(IRunner<SubstitutableContext>)).ShouldBe(1);
        var sp = _sut.BuildServiceProvider();
        sp.GetRequiredService<IChaptersProvider<SubstitutableContext>>().ShouldBeSameAs(customChaptersProvider);
        sp.GetRequiredService<IRunner<SubstitutableContext>>().ShouldBeSameAs(customRunner);
    }

    private class TestContext { }

    private class OtherContext { }
}

// Public so that NSubstitute can proxy IChaptersProvider<T> and IRunner<T> closed over it.
public class SubstitutableContext { }
