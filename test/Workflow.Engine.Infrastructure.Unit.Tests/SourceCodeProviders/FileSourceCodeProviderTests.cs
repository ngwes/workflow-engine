using Shouldly;
using System;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Threading.Tasks;
using Workflow.Engine.Infrastructure.SourceCodeProviders;

namespace Workflow.Engine.Infrastructure.Unit.Tests.SourceCodeProviders;

internal class FileSourceCodeProviderTests
{
    private FileSourceCodeProvider _sut;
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
        var sourceCodeFileContent =
            """
                istruction1;
                istruction2;
            """;
        var file = new MockFileData(sourceCodeFileContent);
        _fileSystem.AddDirectory(Path.Combine("root", "first"));
        _fileSystem.AddFile(Path.Combine("root", "first", "second.json"), file);
        var result = await _sut.Get(Path.Combine("root", "first", "second.json"));

        result.IsRight.ShouldBe(true);
        result.Unwrap().ShouldBeEquivalentTo(new string[] {
            """
                istruction1;
                istruction2;
            """ });
    }

    [Test]
    public async Task Get_ReturnsAnError_WhenTheFileDoesNotExist()
    {
        var sourceCodeFileContent =
            """
                istruction1;
                istruction2;
            """;
        var file = new MockFileData(sourceCodeFileContent);
        _fileSystem.AddDirectory(Path.Combine("root", "first"));
        _fileSystem.AddFile(Path.Combine("root", "first", "third.json"), file);
        var result = await _sut.Get(Path.Combine("root", "first", "second.json"));

        result.IsLeft.ShouldBe(true);
    }

    [Test]
    public async Task Get_WhenSecondOfTwoMissing_ErrorNamesThatPath()
    {
        var existingPath = Path.Combine("root", "first", "existing.cs");
        var missingPath = Path.Combine("root", "first", "missing.cs");
        _fileSystem.AddFile(existingPath, new MockFileData("istruction1;"));

        var result = await _sut.Get(existingPath, missingPath);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-source-code-file-not-found");
        error.Message.ShouldContain(missingPath);
        error.Context.ShouldBe(missingPath);
    }

    [Test]
    public async Task Get_WhenPathIsDirectory_ReturnsNotFound()
    {
        var path = Path.Combine("root", "first");
        _fileSystem.AddDirectory(path);

        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-source-code-file-not-found");
        error.Context.ShouldBe(path);
    }

    [TestCaseSource(typeof(FileSystemSubstitute), nameof(FileSystemSubstitute.UnreadableExceptions))]
    public async Task Get_WhenReadThrowsUnreadableException_ReturnsUnreadable(Exception exception)
    {
        var path = Path.Combine("root", "first", "source.cs");
        var fileSystem = FileSystemSubstitute.WhoseReadFails(path, exception);

        var result = await new FileSourceCodeProvider(fileSystem).Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-source-code-file-unreadable");
        error.Message.ShouldContain(path);
        error.Context.ShouldBe(path);
        error.StackTrace.ShouldContain("disk gone");
    }

    [Test]
    public async Task Get_WhenReadThrowsUnexpectedException_ReturnsExceptionError()
    {
        var path = Path.Combine("root", "first", "source.cs");
        var fileSystem = FileSystemSubstitute.WhoseReadFails(path, new InvalidOperationException("unexpected"));

        var result = await new FileSourceCodeProvider(fileSystem).Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-exception");
        error.Message.ShouldBe("unexpected");
        error.Context.ShouldBe(path);
    }

    [TestCase("", TestName = "Get_WhenPathIsEmpty_ReturnsNotFound")]
    [TestCase("   ", TestName = "Get_WhenPathIsWhitespace_ReturnsNotFound")]
    public async Task Get_WhenPathIsBlank_ReturnsNotFound(string path)
    {
        var result = await _sut.Get(path);

        result.IsLeft.ShouldBeTrue();
        var error = result.UnwrapLeft();
        error.Code.ShouldBe("error-source-code-file-not-found");
        error.Context.ShouldBe(path);
    }

    [Test]
    public async Task Get_WhenPathsNull_ReturnsEmpty()
    {
        var result = await _sut.Get(null);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().ShouldBeEmpty();
    }
}
