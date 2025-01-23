using Shouldly;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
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
}
