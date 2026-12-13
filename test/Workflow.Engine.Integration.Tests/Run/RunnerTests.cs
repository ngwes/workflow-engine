using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.Integration.Tests.Run.Chapters;
using Workflow.Engine.Models;
using Workflow.Engine.Run;

namespace Workflow.Engine.Integration.Tests.Run;

internal class RunnerTests
{
    private Runner<ExecutionContext> _sut;
    private FilePlotProvider _plotProvider;
    private FileSourceCodeProvider _sourceCodeProvider;
    private Compiler _compiler;
    private ChaptersProvider<ExecutionContext> _chaptersProvider;
    private MockFileSystem _fileSystem;

    [SetUp]
    public void SetUp()
    {
        _fileSystem = new();
        _plotProvider = new(_fileSystem);
        _sourceCodeProvider = new(_fileSystem);
        _compiler = new();
        _chaptersProvider = new(_plotProvider, _sourceCodeProvider, _compiler);
        _sut = new(_chaptersProvider);
    }

    [Test]
    public async Task Act_WhenNotAnyBuiltInChapter()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        result.Unwrap().ExecutionMemory.ShouldBeEquivalentTo(
            new Dictionary<string, string>
            {
                {
                    "Compiled",
                    "CompiledChapterValue"
                }
            });
    }

    [Test]
    public async Task Act_WhenBuiltInChapter()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        result.Unwrap().ExecutionMemory.ShouldBeEquivalentTo(
            new Dictionary<string, string>
            {
                {
                    "Compiled",
                    "CompiledChapterValue"
                },
                {
                    "BuiltIn",
                    "CompiledChapterValue plus BuiltInValue"
                }
            });
    }

    [Test]
    public async Task Act_WhenBuiltInChapter_AndSomeError_AndTheErrorStepIsInPlot_ReturnsTheError()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter",
            "ErrorCausingChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ErrorCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsLeft.ShouldBeTrue();

        var error = result.UnwrapLeft();

        error.ShouldBeEquivalentTo(Error.WithCode("error-from-chapter")
                                        .WithMessage("Error from chapter")
                                        .WithContext(new ExecutionContext()
                                                    .AddMemory("Compiled", "CompiledChapterValue")
                                                    .AddMemory("BuiltIn", "CompiledChapterValue plus BuiltInValue")));
    }

    [Test]
    public async Task Act_WhenBuiltInChapter_AndSomeException_AndTheExceptionStepIsInPlot_ReturnsAnErrorWithException()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter",
            "ExceptionCausingChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ExceptionCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsLeft.ShouldBeTrue();

        var error = result.UnwrapLeft();

        error.Code.ShouldBe("error-exception");
        error.Message.ShouldBe("Exception Message");
        error.Context.ShouldBeEquivalentTo(new ExecutionContext()
                                                    .AddMemory("Compiled", "CompiledChapterValue")
                                                    .AddMemory("BuiltIn", "CompiledChapterValue plus BuiltInValue"));
        error.StackTrace.ShouldContain("at Workflow.Engine.Integration.Tests.ExceptionCausingChapter.Forward(ExecutionContext context)");

    }

    [Test]
    public async Task Act_WhenBuiltInChapter_AndSomeError_ButTheErrorIsNotInPlot_LetStillTheFlowContinue()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ErrorCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        result.Unwrap().ExecutionMemory.ShouldBeEquivalentTo(
            new Dictionary<string, string>
            {
                {
                    "Compiled",
                    "CompiledChapterValue"
                },
                {
                    "BuiltIn",
                    "CompiledChapterValue plus BuiltInValue"
                }
            });
    }
    [Test]
    public async Task Act_WhenBuiltInChapter_AndSomeException_ButTheExceptionIsNotInPlot_LetStillTheFlowContinue()
    {
        var chapterToCompile =
           """
           using System.Threading.Tasks;
           using TinyFp;
           using TinyFp.Extensions;
           using Workflow.Engine.Chapters;
           using Workflow.Engine.Models;
           using Workflow.Engine.Integration.Tests.Run;

           namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

           public class CompiledChapter : IChapter<ExecutionContext>
           {
               public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
               {
                   return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
               }
           }
           """;

        var compiledChapterFile = new MockFileData(chapterToCompile);
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(Path.Combine("root", "chapters", "compiledChapter.cs"), compiledChapterFile);

        var plot =
            """
            [
            "CompiledChapter",
            "BuiltInChapter"
            ]
            """;

        var plotFile = new MockFileData(plot);
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(Path.Combine("root", "plot", "plot.json"), plotFile);

        var result = await _sut.Run(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ExceptionCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        result.Unwrap().ExecutionMemory.ShouldBeEquivalentTo(
            new Dictionary<string, string>
            {
                {
                    "Compiled",
                    "CompiledChapterValue"
                },
                {
                    "BuiltIn",
                    "CompiledChapterValue plus BuiltInValue"
                }
            });
    }

    [Test]
    public async Task Run_WhenChapterReturnsNewInstance_AndNextFails_ErrorContextIsLatestContext()
    {
        var plotPath = AddPlot("ReplacingChapter", "ErrorCausingChapter");

        var result = await _sut.Run(plotPath, [new ReplacingChapter(), new ErrorCausingChapter()], [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        ((ExecutionContext)result.UnwrapLeft().Context).ExecutionMemory["Replaced"].ShouldBe("yes");
    }

    [Test]
    public async Task Run_WhenChapterReturnsNewInstance_AndNextThrows_ErrorContextIsLatestContext()
    {
        var plotPath = AddPlot("ReplacingChapter", "ExceptionCausingChapter");

        var result = await _sut.Run(plotPath, [new ReplacingChapter(), new ExceptionCausingChapter()], [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        ((ExecutionContext)result.UnwrapLeft().Context).ExecutionMemory.Keys.ShouldContain("Replaced");
    }

    [Test]
    public async Task Run_WhenChapterErrorAlreadyHasContext_KeepsIt()
    {
        var plotPath = AddPlot("ContextErrorChapter");

        var result = await _sut.Run(plotPath, [new ContextErrorChapter()], [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Context.ShouldBe("payload");
    }

    [Test]
    public async Task Run_WhenChapterFails_SubsequentChaptersDoNotRun()
    {
        var plotPath = AddPlot("ErrorCausingChapter", "AfterErrorChapter");

        var result = await _sut.Run(plotPath, [new ErrorCausingChapter(), new AfterErrorChapter()], [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        ((ExecutionContext)result.UnwrapLeft().Context).ExecutionMemory.Keys.ShouldNotContain("After");
    }

    [Test]
    public async Task Run_WhenContextIsStruct_StateFlowsBetweenChapters()
    {
        var plotPath = AddPlot("IncrementChapter", "IncrementChapterTwo", "FailingCounterChapter");
        var sut = new Runner<CounterStruct>(new ChaptersProvider<CounterStruct>(_plotProvider, _sourceCodeProvider, _compiler));

        var result = await sut.Run(plotPath,
                                   [new IncrementChapter(), new IncrementChapterTwo(), new FailingCounterChapter()],
                                   [typeof(CounterStruct)]);

        result.IsLeft.ShouldBeTrue();
        ((CounterStruct)result.UnwrapLeft().Context).N.ShouldBe(2);
    }

    [Test]
    public async Task Run_WhenEnrichedEpilogueReturnsLeftWithoutContext_ErrorContextIsLatestContext()
    {
        var enricher = new ChaptersEnricher<CounterStruct>(
            () => [c => Either<Error, CounterStruct>.Right(new CounterStruct { N = c.N + 1 }).AsTask()],
            () => [_ => Either<Error, CounterStruct>.Left(Error.WithCode("epilogue-failed")).AsTask()]);
        var sut = new Runner<CounterStruct>(
            new ChaptersProviderEnricher<CounterStruct>(
                new StubChaptersProvider<CounterStruct>(
                    Either<Error, LoadedChapters<CounterStruct>>.Right(new LoadedChapters<CounterStruct>([new IncrementChapter()]))),
                enricher));

        var result = await sut.Run("plot.json", [typeof(CounterStruct)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("epilogue-failed");
        ((CounterStruct)result.UnwrapLeft().Context).N.ShouldBe(2);
    }

    [Test]
    public async Task Run_WhenEnrichedEpilogueThrows_ErrorContextIsLatestContext()
    {
        var enricher = new ChaptersEnricher<CounterStruct>(
            () => [c => Either<Error, CounterStruct>.Right(new CounterStruct { N = c.N + 1 }).AsTask()],
            () => [_ => throw new InvalidOperationException("epilogue-boom")]);
        var sut = new Runner<CounterStruct>(
            new ChaptersProviderEnricher<CounterStruct>(
                new StubChaptersProvider<CounterStruct>(
                    Either<Error, LoadedChapters<CounterStruct>>.Right(new LoadedChapters<CounterStruct>([new IncrementChapter()]))),
                enricher));

        var result = await sut.Run("plot.json", [typeof(CounterStruct)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        result.UnwrapLeft().Message.ShouldBe("epilogue-boom");
        ((CounterStruct)result.UnwrapLeft().Context).N.ShouldBe(2);
    }

    [Test]
    public async Task Run_WhenEnrichedChapterReturnsLeftWithoutContext_ErrorContextIncludesIntroduction()
    {
        var enricher = new ChaptersEnricher<CounterStruct>(
            () => [c => Either<Error, CounterStruct>.Right(new CounterStruct { N = c.N + 1 }).AsTask()],
            () => []);
        var sut = new Runner<CounterStruct>(
            new ChaptersProviderEnricher<CounterStruct>(
                new StubChaptersProvider<CounterStruct>(
                    Either<Error, LoadedChapters<CounterStruct>>.Right(new LoadedChapters<CounterStruct>([new FailingCounterChapter()]))),
                enricher));

        var result = await sut.Run("plot.json", [typeof(CounterStruct)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("failing-counter");
        ((CounterStruct)result.UnwrapLeft().Context).N.ShouldBe(1);
    }

    [Test]
    public async Task Run_WhenChaptersProviderThrows_ReturnsExceptionError()
    {
        var sut = new Runner<ExecutionContext>(new ThrowingChaptersProvider());

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        result.UnwrapLeft().Message.ShouldBe("boom");
    }

    [Test]
    public async Task Run_WhenPlotJsonMalformed_ReturnsInvalidPlotError()
    {
        var chapterPath = AddCompiledChapter();
        var plotPath = Path.Combine("root", "plot", "plot.json");
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(plotPath, new MockFileData("[\"CompiledChapter\",]"));

        var result = await _sut.Run(plotPath, [typeof(ExecutionContext)], chapterPath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-plot-file-invalid");
    }

    [Test]
    public async Task Run_WhenChapterReturnsNewInstance_ReturnsThatInstance()
    {
        var plotPath = AddPlot("ReplacingChapter");

        var result = await _sut.Run(plotPath, [new ReplacingChapter()], [typeof(ExecutionContext)]);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().ExecutionMemory["Replaced"].ShouldBe("yes");
    }

    [Test]
    public async Task Run_WhenContextConstructorThrows_ReturnsExceptionError()
    {
        var sut = new Runner<ThrowingConstructorContext>(
            new StubChaptersProvider<ThrowingConstructorContext>(Either<Error, LoadedChapters<ThrowingConstructorContext>>.Right(new LoadedChapters<ThrowingConstructorContext>([]))));

        var result = await sut.Run("plot.json", [typeof(ThrowingConstructorContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        result.UnwrapLeft().Message.ShouldBe("ctor boom");
    }

    [Test]
    public async Task Run_WhenChaptersProviderReturnsDefaultEither_ReturnsExceptionError()
    {
        // TinyFp rejects Either.Right(null), so the closest a provider can get to "no chapters" is a default Either
        // (a Left whose error is null).
        var sut = new Runner<ExecutionContext>(
            new StubChaptersProvider<ExecutionContext>(default(Either<Error, LoadedChapters<ExecutionContext>>)));

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
    }

    [Test]
    public async Task Run_DisposesLoadedChapters_EvenWhenChapterThrows()
    {
        var owner = new RecordingDisposable();
        var sut = new Runner<ExecutionContext>(
            new StubChaptersProvider<ExecutionContext>(
                Either<Error, LoadedChapters<ExecutionContext>>.Right(
                    new LoadedChapters<ExecutionContext>([new ExceptionCausingChapter()], owner))));

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        owner.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task Run_DisposesLoadedChapters_AfterSuccessfulRun()
    {
        var owner = new RecordingDisposable();
        var sut = new Runner<ExecutionContext>(
            new StubChaptersProvider<ExecutionContext>(
                Either<Error, LoadedChapters<ExecutionContext>>.Right(
                    new LoadedChapters<ExecutionContext>([new ReplacingChapter()], owner))));

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsRight.ShouldBeTrue();
        owner.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task Run_DisposesLoadedChapters_WhenChapterReturnsLeft()
    {
        var owner = new RecordingDisposable();
        var sut = new Runner<ExecutionContext>(
            new StubChaptersProvider<ExecutionContext>(
                Either<Error, LoadedChapters<ExecutionContext>>.Right(
                    new LoadedChapters<ExecutionContext>([new ErrorCausingChapter()], owner))));

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-from-chapter");
        owner.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task Run_WhenUnloadThrows_ReturnsChapterResult()
    {
        var sut = new Runner<ExecutionContext>(
            new StubChaptersProvider<ExecutionContext>(
                Either<Error, LoadedChapters<ExecutionContext>>.Right(
                    new LoadedChapters<ExecutionContext>([new ReplacingChapter()], new ThrowingDisposable()))));

        var result = await sut.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().ExecutionMemory["Replaced"].ShouldBe("yes");
    }

    [Test]
    public async Task Run_ParallelRuns_AllSucceedIndependently()
    {
        var compiler = new TrackingCompiler(_compiler);
        var sut = new Runner<ExecutionContext>(new ChaptersProvider<ExecutionContext>(_plotProvider, _sourceCodeProvider, compiler));
        var chapterPath = AddCompiledChapter();
        var plotPath = AddPlot("CompiledChapter");

        var results = await Task.WhenAll(Enumerable.Range(0, 20)
                                                   .Select(_ => Task.Run(() => sut.Run(plotPath, [typeof(ExecutionContext)], chapterPath))));

        results.ShouldAllBe(r => r.IsRight && r.Unwrap().ExecutionMemory.ContainsKey("Compiled"));
        compiler.LoadContexts.Select(loadContext => loadContext.Name).Distinct().Count().ShouldBe(20);

        for (var i = 0; compiler.LoadContexts.Any(loadContext => loadContext.Reference.IsAlive) && i < 10; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        compiler.LoadContexts.ShouldAllBe(loadContext => !loadContext.Reference.IsAlive);
    }

    [Test]
    public async Task Run_WhenRunSucceeds_UnloadsCompiledAssembly()
    {
        var compiler = new TrackingCompiler(_compiler);
        var sut = new Runner<ExecutionContext>(new ChaptersProvider<ExecutionContext>(_plotProvider, _sourceCodeProvider, compiler));
        var chapterPath = AddCompiledChapter();
        var plotPath = AddPlot("CompiledChapter");

        var result = await sut.Run(plotPath, [typeof(ExecutionContext)], chapterPath);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().ExecutionMemory.Keys.ShouldContain("Compiled");
        var loadContext = compiler.LoadContexts.ShouldHaveSingleItem();
        loadContext.Unloaded.ShouldBeTrue();

        for (var i = 0; loadContext.Reference.IsAlive && i < 10; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        loadContext.Reference.IsAlive.ShouldBeFalse();
    }

    private string AddPlot(params string[] chapterNames)
    {
        var plotPath = Path.Combine("root", "plot", "plot.json");
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(plotPath, new MockFileData(JsonSerializer.Serialize(chapterNames)));
        return plotPath;
    }

    // The chapter is synchronous: when Run returns no compiled code is left on the stack, so a test can
    // check right away that the run's load context is collected.
    private string AddCompiledChapter()
    {
        var chapterPath = Path.Combine("root", "chapters", "compiledChapter.cs");
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(chapterPath, new MockFileData(
            """
            using System.Threading.Tasks;
            using TinyFp;
            using TinyFp.Extensions;
            using Workflow.Engine.Chapters;
            using Workflow.Engine.Models;
            using Workflow.Engine.Integration.Tests.Run;

            namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

            public class CompiledChapter : IChapter<ExecutionContext>
            {
                public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
                {
                    return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Compiled", "CompiledChapterValue"))).AsTask();
                }
            }
            """));
        return chapterPath;
    }

    private sealed class ThrowingChaptersProvider : IChaptersProvider<ExecutionContext>
    {
        public Task<Either<Error, LoadedChapters<ExecutionContext>>> Get(
            string plotPath,
            IChapter<ExecutionContext>[] builtInChapters,
            Type[] externalTypes,
            params string[] sourceCodePaths)
            => throw new InvalidOperationException("boom");
    }

    private sealed class StubChaptersProvider<TContext>(Either<Error, LoadedChapters<TContext>> chapters) : IChaptersProvider<TContext> where TContext : new()
    {
        public Task<Either<Error, LoadedChapters<TContext>>> Get(
            string plotPath,
            IChapter<TContext>[] builtInChapters,
            Type[] externalTypes,
            params string[] sourceCodePaths)
            => Task.FromResult(chapters);
    }

    private sealed class RecordingDisposable : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class ThrowingDisposable : IDisposable
    {
        public void Dispose() => throw new InvalidOperationException("unload boom");
    }

    private sealed class ThrowingConstructorContext
    {
        public ThrowingConstructorContext() => throw new InvalidOperationException("ctor boom");
    }
}