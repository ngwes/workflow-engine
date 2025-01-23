using Microsoft.CodeAnalysis;
using PipelineFp.Pipelines;
using PipelineFp.Steps;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Workflow.Engine.Compilation;
using Workflow.Engine.Models;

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
                .Where(x => typeof(IAsyncStep<Error, ExecutionContext>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                .Select(Activator.CreateInstance)
                .Cast<IAsyncStep<Error, ExecutionContext>>()
                .ToList();

        var pipelineResult = await Pipeline<ExecutionContext>
            .Given(new ExecutionContext())
            .Flow(steps);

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