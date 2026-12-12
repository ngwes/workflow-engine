using Shouldly;
using System;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json;
using System.Threading.Tasks;
using Workflow.Engine.Infrastructure.PlotProviders;

namespace Workflow.Engine.Infrastructure.Unit.Tests.PlotProviders;

internal class FilePlotProviderTests
{
    private FilePlotProvider _sut;
    private MockFileSystem _fileSystem;

    [SetUp]
    public void SetUp()
    {
        _fileSystem = new MockFileSystem();
        _sut = new(_fileSystem);
    }

    [Test]
    public async Task Get_ReturnsTheRightChapters_WhenThereAreNoErrors()
    {
        var plotFileContent =
            """
            [
                "firstChapter",
                "secondChapter"
            ]
            """;
        var file = new MockFileData(plotFileContent);
        _fileSystem.AddDirectory(Path.Combine("root", "first"));
        _fileSystem.AddFile(Path.Combine("root", "first", "second.json"), file);
        var result = await _sut.Get(Path.Combine("root", "first", "second.json"));

        result.IsRight.ShouldBe(true);
        result.Unwrap().Chapters.ShouldBeEquivalentTo(new string[] { "firstChapter", "secondChapter" });
    }

    [Test]
    public async Task Get_ReturnsAnError_WhenTheFileDoesNotExist()
    {
        var plotFileContent =
            """
            [
                "firstChapter",
                "secondChapter"
            ]
            """;
        var file = new MockFileData(plotFileContent);
        _fileSystem.AddDirectory(Path.Combine("root", "first"));
        _fileSystem.AddFile(Path.Combine("root", "first", "third.json"), file);
        var result = await _sut.Get(Path.Combine("root", "first", "second.json"));

        result.IsLeft.ShouldBe(true);
    }

    [Test]
    public async Task Get_WhenMissing_ErrorNamesPath()
    {
        var path = Path.Combine("root", "first", "missing.json");

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-not-found");
        error.Message.ShouldContain(path);
        error.Context.ShouldBe(path);
    }

    [TestCase("[\"A\",]", TestName = "Get_WhenJsonHasTrailingComma_ReturnsInvalid")]
    [TestCase("null", TestName = "Get_WhenJsonIsNull_ReturnsInvalid")]
    [TestCase("{\"chapters\":[\"A\"]}", TestName = "Get_WhenJsonIsObject_ReturnsInvalid")]
    public async Task Get_WhenJsonIsInvalid_ReturnsInvalid(string content)
    {
        var path = Path.Combine("root", "first", "plot.json");
        _fileSystem.AddFile(path, new MockFileData(content));

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-invalid");
        error.Message.ShouldContain(path);
        error.Context.ShouldBe(path);
    }

    [TestCase("[\"A\",]", TestName = "Get_WhenJsonHasTrailingComma_KeepsJsonExceptionInStackTrace")]
    [TestCase("{\"chapters\":[\"A\"]}", TestName = "Get_WhenJsonIsObject_KeepsJsonExceptionInStackTrace")]
    public async Task Get_WhenJsonIsMalformed_KeepsJsonExceptionInStackTrace(string content)
    {
        var path = Path.Combine("root", "first", "plot.json");
        _fileSystem.AddFile(path, new MockFileData(content));

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-invalid");
        error.StackTrace.ShouldContain(nameof(JsonException));
    }

    [Test]
    public async Task Get_WhenJsonIsNull_HasNoStackTrace()
    {
        var path = Path.Combine("root", "first", "plot.json");
        _fileSystem.AddFile(path, new MockFileData("null"));

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-invalid");
        error.StackTrace.ShouldBeEmpty();
    }

    [Test]
    public async Task Get_WhenPathIsDirectory_ReturnsNotFound()
    {
        var path = Path.Combine("root", "first");
        _fileSystem.AddDirectory(path);

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-not-found");
        error.Context.ShouldBe(path);
    }

    [TestCaseSource(typeof(FileSystemSubstitute), nameof(FileSystemSubstitute.UnreadableExceptions))]
    public async Task Get_WhenReadThrowsUnreadableException_ReturnsUnreadable(Exception exception)
    {
        var path = Path.Combine("root", "first", "plot.json");
        var fileSystem = FileSystemSubstitute.WhoseReadFails(path, exception);

        var result = await new FilePlotProvider(fileSystem).Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-unreadable");
        error.Message.ShouldContain(path);
        error.Context.ShouldBe(path);
        error.StackTrace.ShouldContain("disk gone");
    }

    [Test]
    public async Task Get_WhenReadThrowsUnexpectedException_ReturnsExceptionError()
    {
        var path = Path.Combine("root", "first", "plot.json");
        var fileSystem = FileSystemSubstitute.WhoseReadFails(path, new InvalidOperationException("unexpected"));

        var result = await new FilePlotProvider(fileSystem).Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-exception");
        error.Message.ShouldBe("unexpected");
        error.Context.ShouldBe(path);
    }

    [TestCase("", TestName = "Get_WhenPathIsEmpty_ReturnsNotFound")]
    [TestCase("   ", TestName = "Get_WhenPathIsWhitespace_ReturnsNotFound")]
    [TestCase(null, TestName = "Get_WhenPathIsNull_ReturnsNotFound")]
    public async Task Get_WhenPathIsBlank_ReturnsNotFound(string path)
    {
        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-plot-file-not-found");
        error.Context.ShouldBe(path);
    }
}
