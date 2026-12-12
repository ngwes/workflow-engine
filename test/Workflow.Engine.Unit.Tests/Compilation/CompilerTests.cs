using Microsoft.CodeAnalysis;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Workflow.Engine.Chapters;
using Workflow.Engine.Compilation;
using Workflow.Engine.TestSupport;

namespace Workflow.Engine.Unit.Tests.Compilation;

internal class CompilerTests
{
    private Compiler _sut;

    [SetUp]
    public void SetUp()
    {
        _sut = new();
    }

    [Test]
    public async Task Get_ReturnsTheRightChapters_WhenThereAreNoErrors()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStep.cs"));
        var source2 = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStepSecond.cs"));

        var resultAssembly = _sut.Compile([source, source2], [MetadataReference.CreateFromFile(typeof(ExecutionContext).Assembly.Location)]);

        resultAssembly.IsRight.ShouldBeTrue();

        var steps = resultAssembly.Unwrap().ExportedTypes
                .Where(x => typeof(IChapter<ExecutionContext>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                .Select(Activator.CreateInstance)
                .Cast<IChapter<ExecutionContext>>()
                .ToList();

        var pipelineResult = await ChapterSequence.Run(new ExecutionContext(), steps);

        pipelineResult.IsRight.ShouldBeTrue();

        pipelineResult.Unwrap().ShouldBeEquivalentTo(new ExecutionContext().AddMemory("First", "FirstValue").AddMemory("Second", "SecondValue"));
    }

    [Test]
    public async Task Get_ReturnsAnError_WhenThereAreCompilationErrors()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStepWithErrors.cs"));

        var resultAssembly = _sut.Compile([source], [MetadataReference.CreateFromFile(typeof(ExecutionContext).Assembly.Location)]);

        resultAssembly.IsLeft.ShouldBeTrue();
    }
}