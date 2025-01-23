using Shouldly;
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
}
