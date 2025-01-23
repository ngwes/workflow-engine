using Shouldly;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;
using System.Threading.Tasks;
using TinyFp.Extensions;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Infrastructure.PlotProviders;
using Workflow.Engine.Infrastructure.SourceCodeProviders;
using Workflow.Engine.Integration.Tests.Run;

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

        var chapters = result.Unwrap();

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

        var chapters = result.Unwrap();

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter" });
    }

    [Test]
    public async Task Get_WhenBuiltInChapter_AndSomeError_AndTheErrorStepIsInPlot_ReturnsTheError()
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

        var chapters = result.Unwrap();

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter", "ErrorCausingChapter" });
    }

    [Test]
    public async Task Get_WhenBuiltInChapter_AndSomeException_AndTheExceptionStepIsInPlot_ReturnsAnErrorWithException()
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

        var chapters = result.Unwrap();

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

        var chapters = result.Unwrap();

        chapters.Select(x => x.GetType().Name).ToList().Map(_ => _).ShouldBeEquivalentTo(new List<string> { "CompiledChapter", "BuiltInChapter" });
    }
}
