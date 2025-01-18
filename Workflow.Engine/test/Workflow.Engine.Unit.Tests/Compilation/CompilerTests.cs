using PipelineFp.Pipelines;
using PipelineFp.Steps;
using Shouldly;
using System.IO.Abstractions.TestingHelpers;
using Workflow.Engine.Compilation;
using Workflow.Engine.Models;

namespace Workflow.Engine.Unit.Tests.Compilation;
internal class CompilerTests
{
    private Compiler _sut;
    private MockFileSystem _fileSystem;

    [SetUp]
    public void SetUp()
    {
        _fileSystem = new MockFileSystem();
        _sut = new();
    }

    [Test]
    public async Task Get_ReturnsTheRightChapters_WhenThereAreNoErrors()
    {
        var source = File.ReadAllText(".\\Stubs\\TestStep.cs");
        var source2 = File.ReadAllText(".\\Stubs\\TestStepSecond.cs");

        var resultAssembly = _sut.Compile([source, source2]);

        resultAssembly.IsRight.ShouldBeTrue();

        var steps = resultAssembly.Unwrap().ExportedTypes
                .Where(x => typeof(IAsyncStep<Error, Models.ExecutionContext>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                .Select(Activator.CreateInstance)
                .Cast<IAsyncStep<Error, Models.ExecutionContext>>()
                .ToList();

        var pipelineResult = await Pipeline<Models.ExecutionContext>
            .Given(new Models.ExecutionContext())
            .Flow(steps);

        pipelineResult.IsRight.ShouldBeTrue();

        pipelineResult.Unwrap().ShouldBeEquivalentTo(new Models.ExecutionContext
        {
            ExecutionMemory = new()
            {
                ["First"] = "FirstValue",
                ["Second"] = "SecondValue",
            }
        });
    }
}
