using PipelineFp.Pipelines;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Models;
using Workflow.Engine.Unit.Tests.Compilation;

namespace Workflow.Engine.Unit.Tests.BehaviourEnrichment;

internal class ChaptersEnricherTests
{
    private ChaptersEnricher<ExecutionContext> _sut;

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

    [SetUp]
    public void Setup()
    {
        _sut = new(
            [new FirstBuiltInChapter(), new SecondBuiltInChapter()],
            [FirstIntroduction, SecondIntroduction],
            [FirstEpilogue, SecondEpilogue]);
    }

    [Test]
    public async Task Enrich_CorrectlyEnrichChaptersWithIntroductionAndEpilogue_AndDoesItInRegistrationOrder()
    {
        var decoratedChapters = _sut.Enrich();

        var pipelineResult = await Pipeline<ExecutionContext>
            .Given(new ExecutionContext())
            .Flow(decoratedChapters);

        pipelineResult.IsRight.ShouldBeTrue();

        var result = pipelineResult.Unwrap();

        result.ShouldBeEquivalentTo(new ExecutionContext()
                                         .AddMemory("FirstIntroduction", "FirstIntroductionValue")
                                         .AddMemory("SecondIntroduction", "SecondIntroductionValue")
                                         .AddMemory("First", "FirstValue")
                                         .AddMemory("FirstEpilogue", "FirstEpilogueValue")
                                         .AddMemory("SecondEpilogue", "SecondEpilogueValue")
                                         .AddMemory("FirstIntroduction 0", "FirstIntroductionValue")
                                         .AddMemory("SecondIntroduction 1", "SecondIntroductionValue")
                                         .AddMemory("Second", "FirstValue plus SecondValue")
                                         .AddMemory("FirstEpilogue 2", "FirstEpilogueValue")
                                         .AddMemory("SecondEpilogue 3", "SecondEpilogueValue"));
    }
}

public class FirstBuiltInChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("First", "FirstValue"))).AsTask();
    }
}

public class SecondBuiltInChapter : IChapter<ExecutionContext>
{
    public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
    {
        return Either<Error, ExecutionContext>.Right(context.Tee(_ => _.AddMemory("Second", $"{_.ExecutionMemory.GetValueOrDefault("First")} plus SecondValue"))).AsTask();
    }
}
