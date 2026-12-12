using Shouldly;
using System;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.Integration.Tests.Run;
using Workflow.Engine.Models;
using Workflow.Engine.Run;
using Workflow.Engine.TestSupport;

namespace Workflow.Engine.Integration.Tests.Chapters;

internal class ChaptersProviderEnricherTests
{
    private FilePlotProvider _plotProvider;
    private FileSourceCodeProvider _sourceCodeProvider;
    private Compiler _compiler;
    private ChaptersProvider<ExecutionContext> _chaptersProvider;
    private ChaptersProviderEnricher<ExecutionContext> _sut;
    private ChaptersEnricher<ExecutionContext> _enricher;
    private MockFileSystem _fileSystem;

    static Func<ExecutionContext, Task<Either<Error, ExecutionContext>>> FirstIntroduction
        => c => c.AddMemoryWithAutoincrement("FirstIntroduction", "FirstIntroductionValue")
        .Map(_ => Either<Error, ExecutionContext>.Right(_))
        .AsTask();

    static Func<ExecutionContext, Task<Either<Error, ExecutionContext>>> SecondIntroduction
        => c => c.AddMemoryWithAutoincrement("SecondIntroduction", "SecondIntroductionValue")
        .Map(_ => Either<Error, ExecutionContext>.Right(_))
        .AsTask();

    static Func<ExecutionContext, Task<Either<Error, ExecutionContext>>> FirstEpilogue
        => c => c.AddMemoryWithAutoincrement("FirstEpilogue", "FirstEpilogueValue")
        .Map(_ => Either<Error, ExecutionContext>.Right(_))
        .AsTask();

    static Func<ExecutionContext, Task<Either<Error, ExecutionContext>>> SecondEpilogue
        => c => c.AddMemoryWithAutoincrement("SecondEpilogue", "SecondEpilogueValue")
        .Map(_ => Either<Error, ExecutionContext>.Right(_))
        .AsTask();

    private readonly IntroductionsProvider<ExecutionContext> Introductions = () => [FirstIntroduction, SecondIntroduction];
    private readonly EpiloguesProvider<ExecutionContext> Epilogues = () => [FirstEpilogue, SecondEpilogue];

    [SetUp]
    public void SetUp()
    {
        _fileSystem = new();
        _plotProvider = new(_fileSystem);
        _sourceCodeProvider = new(_fileSystem);
        _compiler = new();
        _chaptersProvider = new(_plotProvider, _sourceCodeProvider, _compiler);
        _enricher = new(Introductions, Epilogues);
        _sut = new(_chaptersProvider, _enricher);
    }

    [Test]
    public async Task Get_WhenNotAnyBuiltInChapter()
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

        var result = await _sut.Get(Path.Combine("root", "plot", "plot.json"), [], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        var chapters = result.Unwrap().Chapters;

        var pipelineResult = await ChapterSequence.Run(new ExecutionContext(), chapters);

        pipelineResult.IsRight.ShouldBeTrue();

        pipelineResult.Unwrap().ShouldBeEquivalentTo(new ExecutionContext()
                                         .AddMemory("FirstIntroduction", "FirstIntroductionValue")
                                         .AddMemory("SecondIntroduction", "SecondIntroductionValue")
                                         .AddMemory("Compiled", "CompiledChapterValue")
                                         .AddMemory("FirstEpilogue", "FirstEpilogueValue")
                                         .AddMemory("SecondEpilogue", "SecondEpilogueValue"));
    }

    [Test]
    public async Task Get_WhenIntroductionsProviderThrows_ReturnsExceptionError()
    {
        var inner = new StubChaptersProvider(new LoadedChapters<ExecutionContext>([new NoOpChapter()]));
        var enricher = new ChaptersEnricher<ExecutionContext>(() => throw new InvalidOperationException("introductions-boom"), Epilogues);
        var sut = new ChaptersProviderEnricher<ExecutionContext>(inner, enricher);

        var result = await sut.Get("plot.json", [], []);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
    }

    [Test]
    public async Task Get_WhenEnrichThrows_DisposesInnerSet()
    {
        var owner = new RecordingDisposable();
        var inner = new StubChaptersProvider(new LoadedChapters<ExecutionContext>([new NoOpChapter()], owner));
        var enricher = new ChaptersEnricher<ExecutionContext>(() => throw new InvalidOperationException("introductions-boom"), Epilogues);
        var sut = new ChaptersProviderEnricher<ExecutionContext>(inner, enricher);

        var result = await sut.Get("plot.json", [], []);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        owner.Disposed.ShouldBeTrue();
    }

    [Test]
    public async Task Run_AfterSuccessfulRun_DisposesInnerSetOwnerThroughEnrichedSet()
    {
        var owner = new RecordingDisposable();
        var inner = new StubChaptersProvider(new LoadedChapters<ExecutionContext>([new NoOpChapter()], owner));
        var runner = new Runner<ExecutionContext>(new ChaptersProviderEnricher<ExecutionContext>(inner, _enricher));

        var result = await runner.Run("plot.json", [typeof(ExecutionContext)]);

        result.IsRight.ShouldBeTrue();
        owner.Disposed.ShouldBeTrue();
    }

    private sealed class RecordingDisposable : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class StubChaptersProvider(LoadedChapters<ExecutionContext> chapters) : IChaptersProvider<ExecutionContext>
    {
        public Task<Either<Error, LoadedChapters<ExecutionContext>>> Get(
            string plotPath,
            IChapter<ExecutionContext>[] builtInChapters,
            Type[] externalTypes,
            params string[] sourceCodePaths)
            => Either<Error, LoadedChapters<ExecutionContext>>.Right(chapters).AsTask();
    }

    private sealed class NoOpChapter : IChapter<ExecutionContext>
    {
        public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
            => Either<Error, ExecutionContext>.Right(context).AsTask();
    }
}
