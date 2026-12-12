using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.Integration.Tests.Run;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;

namespace Workflow.Engine.Integration.Tests.Chapters;

internal class ChaptersProviderTests
{
    private FilePlotProvider _plotProvider;
    private FileSourceCodeProvider _sourceCodeProvider;
    private Compiler _compiler;
    private ChaptersProvider<ExecutionContext> _sut;
    private MockFileSystem _fileSystem;

    [SetUp]
    public void SetUp()
    {
        _fileSystem = new();
        _plotProvider = new(_fileSystem);
        _sourceCodeProvider = new(_fileSystem);
        _compiler = new();
        _sut = new(_plotProvider, _sourceCodeProvider, _compiler);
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

        chapters.Select(x => x.GetType().Name).ToList().ShouldBeEquivalentTo(new List<string> { "CompiledChapter" });
    }

    [Test]
    public async Task Get_WhenBuiltInChapter()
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

        var result = await _sut.Get(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        var chapters = result.Unwrap().Chapters;

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter" });
    }

    [Test]
    public async Task Get_WhenErrorStepIsInPlot_ReturnsItInPlotOrder()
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

        var result = await _sut.Get(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ErrorCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        var chapters = result.Unwrap().Chapters;

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter", "ErrorCausingChapter" });
    }

    [Test]
    public async Task Get_WhenExceptionStepIsInPlot_ReturnsItInPlotOrder()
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

        var result = await _sut.Get(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ExceptionCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        var chapters = result.Unwrap().Chapters;

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter", "ExceptionCausingChapter" });

    }

    [Test]
    public async Task Get_WhenBuiltInChapter_AndSomeException_ButTheExceptionIsNotInPlot_LetStillTheFlowContinue()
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

        var result = await _sut.Get(Path.Combine("root", "plot", "plot.json"), [new BuiltInChapter(), new ExceptionCausingChapter()], [typeof(ExecutionContext)], Path.Combine("root", "chapters", "compiledChapter.cs"));

        result.IsRight.ShouldBeTrue();

        var chapters = result.Unwrap().Chapters;

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter" });
    }

    [Test]
    public async Task Get_WhenPlotProviderThrows_ReturnsExceptionError()
    {
        var sut = new ChaptersProvider<ExecutionContext>(new ThrowingPlotProvider(), _sourceCodeProvider, _compiler);

        var result = await sut.Get("plot.json", [], [typeof(ExecutionContext)]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
    }

    [Test]
    public async Task Get_WhenUnlistedCompiledChapterHasNoParameterlessCtor_ReturnsPlotChapters()
    {
        var plotPath = AddPlot("CompiledChapter");
        var sourcePath = AddSource(
            ChapterClass("CompiledChapter"),
            ChapterClass("NoCtorChapter", "public NoCtorChapter(int x) { }"));

        var result = await _sut.Get(plotPath, [], [typeof(ExecutionContext)], sourcePath);

        result.IsRight.ShouldBeTrue();
        Names(result).ShouldBe(["CompiledChapter"]);
    }

    [Test]
    public async Task Get_WhenPlotChapterHasNoParameterlessCtor_ReturnsInstantiationError()
    {
        var plotPath = AddPlot("NoCtorChapter");
        var sourcePath = AddSource(
            ChapterClass("CompiledChapter"),
            ChapterClass("NoCtorChapter", "public NoCtorChapter(int x) { }"));

        var result = await _sut.Get(plotPath, [], [typeof(ExecutionContext)], sourcePath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-chapter-instantiation");
        result.UnwrapLeft().Message.ShouldContain("NoCtorChapter");
    }

    [Test]
    public async Task Get_WhenPlotChapterCtorThrows_ReturnsInstantiationError()
    {
        var plotPath = AddPlot("ThrowingCtorChapter");
        var sourcePath = AddSource(
            ChapterClass("ThrowingCtorChapter", "public ThrowingCtorChapter() { throw new InvalidOperationException(\"ctor-boom\"); }"));

        var result = await _sut.Get(plotPath, [], [typeof(ExecutionContext)], sourcePath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-chapter-instantiation");
        result.UnwrapLeft().Message.ShouldContain("ctor-boom");
    }

    [Test]
    public async Task Get_WhenCompiledOpenGenericChapterExists_IgnoresIt()
    {
        var plotPath = AddPlot("CompiledChapter");
        var sourcePath = AddSource(
            ChapterClass("CompiledChapter"),
            """
            public class Gen<X> : IChapter<ExecutionContext>
            {
                public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
                    => Either<Error, ExecutionContext>.Right(context).AsTask();
            }
            """);

        var result = await _sut.Get(plotPath, [], [typeof(ExecutionContext)], sourcePath);

        result.IsRight.ShouldBeTrue();
    }

    [Test]
    public async Task Get_WhenCompiledAndBuiltInShareName_ReturnsAmbiguousError()
    {
        var plotPath = AddPlot("BuiltInChapter");
        var sourcePath = AddSource(ChapterClass("BuiltInChapter"));

        var result = await _sut.Get(plotPath, [new BuiltInChapter()], [typeof(ExecutionContext)], sourcePath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-ambiguous-chapter");
        result.UnwrapLeft().Message.ShouldContain("BuiltInChapter");
    }

    [Test]
    public async Task Get_WhenSameBuiltInInstancePassedTwice_ReturnsItOnce()
    {
        var plotPath = AddPlot("BuiltInChapter");
        var builtIn = new BuiltInChapter();

        var result = await _sut.Get(plotPath, [builtIn, builtIn], [typeof(ExecutionContext)]);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().Chapters.Length.ShouldBe(1);
    }

    [Test]
    public async Task Get_WhenPlotRepeatsName_ReturnsChapterAtEachPosition()
    {
        var plotPath = AddPlot("CompiledChapter", "BuiltInChapter", "CompiledChapter");
        var sourcePath = AddSource(ChapterClass("CompiledChapter"));

        var result = await _sut.Get(plotPath, [new BuiltInChapter()], [typeof(ExecutionContext)], sourcePath);

        result.IsRight.ShouldBeTrue();
        Names(result).ShouldBe(["CompiledChapter", "BuiltInChapter", "CompiledChapter"]);
        result.Unwrap().Chapters[2].ShouldBeSameAs(result.Unwrap().Chapters[0]);
    }

    [Test]
    public async Task Get_WhenArgumentsAreNull_DoesNotThrow()
    {
        var plotPath = AddPlot("X");

        var result = await _sut.Get(plotPath, null, null, null);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().Chapters.ShouldBeEmpty();
    }

    [Test]
    public async Task Get_WhenSourcePathElementIsNull_ReturnsSourceNotFound()
    {
        var plotPath = AddPlot("X");

        var result = await _sut.Get(plotPath, [], [typeof(ExecutionContext)], [null]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-source-code-file-not-found");
    }

    [Test]
    public async Task Get_WhenExternalTypeElementIsNull_ReturnsInvalidReference()
    {
        var plotPath = AddPlot("X");

        var result = await _sut.Get(plotPath, [], [null]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-invalid-reference");
    }

    [Test]
    public async Task Get_WhenSelectionThrows_UnloadsCompiledAssembly()
    {
        var compiler = new TrackingCompiler(_compiler);
        var sut = new ChaptersProvider<ExecutionContext>(new NullChaptersPlotProvider(), _sourceCodeProvider, compiler);
        var sourcePath = AddSource(ChapterClass("CompiledChapter"));

        var result = await sut.Get("plot.json", [], [typeof(ExecutionContext)], sourcePath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-exception");
        var loadContext = compiler.LoadContexts.ShouldHaveSingleItem();
        loadContext.Unloaded.ShouldBeTrue();

        for (var i = 0; loadContext.Reference.IsAlive && i < 10; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        loadContext.Reference.IsAlive.ShouldBeFalse();
    }

    [Test]
    public async Task Get_WhenSelectionReturnsLeft_UnloadsCompiledAssembly()
    {
        var compiler = new TrackingCompiler(_compiler);
        var sut = new ChaptersProvider<ExecutionContext>(_plotProvider, _sourceCodeProvider, compiler);
        var plotPath = AddPlot("ThrowingCtorChapter");
        var sourcePath = AddSource(
            ChapterClass("ThrowingCtorChapter", "public ThrowingCtorChapter() { throw new InvalidOperationException(\"ctor-boom\"); }"));

        var result = await sut.Get(plotPath, [], [typeof(ExecutionContext)], sourcePath);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-chapter-instantiation");
        compiler.LoadContexts.ShouldHaveSingleItem().Unloaded.ShouldBeTrue();
    }

    private static IEnumerable<string> Names(Either<Error, LoadedChapters<ExecutionContext>> result)
        => result.Unwrap().Chapters.Select(c => c.GetType().Name);

    private string AddPlot(params string[] chapterNames)
    {
        var plotPath = Path.Combine("root", "plot", "plot.json");
        _fileSystem.AddDirectory(Path.Combine("root", "plot"));
        _fileSystem.AddFile(plotPath, new MockFileData(JsonSerializer.Serialize(chapterNames)));
        return plotPath;
    }

    private string AddSource(params string[] declarations)
    {
        var sourcePath = Path.Combine("root", "chapters", "chapters.cs");
        var source = $$"""
            using System;
            using System.Threading.Tasks;
            using TinyFp;
            using TinyFp.Extensions;
            using Workflow.Engine.Chapters;
            using Workflow.Engine.Models;
            using Workflow.Engine.Integration.Tests.Run;

            namespace Workflow.Engine.Infrastructure.Unit.Tests.Stubs;

            {{string.Join(Environment.NewLine, declarations)}}
            """;
        _fileSystem.AddDirectory(Path.Combine("root", "chapters"));
        _fileSystem.AddFile(sourcePath, new MockFileData(source));
        return sourcePath;
    }

    private static string ChapterClass(string name, string members = "")
        => $$"""
            public class {{name}} : IChapter<ExecutionContext>
            {
                {{members}}

                public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
                    => Either<Error, ExecutionContext>.Right(context).AsTask();
            }
            """;

    private sealed class ThrowingPlotProvider : IPlotProvider
    {
        public Task<Either<Error, Plot>> Get(string plotPath)
            => throw new TimeoutException("plot timeout");
    }

    // A Plot without a chapter list makes the selection throw after the compile has succeeded.
    private sealed class NullChaptersPlotProvider : IPlotProvider
    {
        public Task<Either<Error, Plot>> Get(string plotPath)
            => Either<Error, Plot>.Right((Plot)RuntimeHelpers.GetUninitializedObject(typeof(Plot))).AsTask();
    }
}
