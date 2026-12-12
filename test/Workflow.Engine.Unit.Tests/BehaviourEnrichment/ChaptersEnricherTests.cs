using Shouldly;
using System;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Models;
using Workflow.Engine.TestSupport;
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

    private readonly IntroductionsProvider<ExecutionContext> Introductions = () => [FirstIntroduction, SecondIntroduction];
    private readonly EpiloguesProvider<ExecutionContext> Epilogues = () => [FirstEpilogue, SecondEpilogue];

    [SetUp]
    public void Setup()
    {
        _sut = new(Introductions, Epilogues);
    }

    [Test]
    public async Task Enrich_CorrectlyEnrichChaptersWithIntroductionAndEpilogue_AndDoesItInRegistrationOrder()
    {
        var decoratedChapters = _sut.Enrich([new FirstBuiltInChapter(), new SecondBuiltInChapter()]);

        var pipelineResult = await ChapterSequence.Run(new ExecutionContext(), decoratedChapters);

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

    [Test]
    public async Task Enrich_WhenNoIntroductions_RunsChapterThenEpilogues()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(() => [], () => [FirstEpilogue]);

        var enriched = sut.Enrich([BuiltIn("FirstBuiltIn")]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsRight.ShouldBeTrue();
        var memory = result.Unwrap().ExecutionMemory;
        memory.Keys.ShouldBe(["FirstBuiltIn", "FirstEpilogue"]);
    }

    [Test]
    public async Task Enrich_WhenNoEpilogues_RunsIntroductionsThenChapter()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(() => [FirstIntroduction], () => []);

        var enriched = sut.Enrich([BuiltIn("FirstBuiltIn")]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsRight.ShouldBeTrue();
        var memory = result.Unwrap().ExecutionMemory;
        memory.Keys.ShouldBe(["FirstIntroduction", "FirstBuiltIn"]);
    }

    [Test]
    public void Enrich_WhenBothEmpty_ReturnsOriginalInstances()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(() => [], () => []);
        var chapter = BuiltIn("FirstBuiltIn");

        var enriched = sut.Enrich([chapter]);

        enriched.Length.ShouldBe(1);
        enriched[0].ShouldBeSameAs(chapter);
    }

    [Test]
    public void Enrich_WhenProvidersReturnNull_ReturnsOriginalInstances()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(() => null, () => null);
        var chapter = BuiltIn("FirstBuiltIn");

        var enriched = sut.Enrich([chapter]);

        enriched.Length.ShouldBe(1);
        enriched[0].ShouldBeSameAs(chapter);
    }

    [Test]
    public async Task Enrich_WhenChapterReturnsNewInstance_EpilogueReceivesIt()
    {
        var returnedInstance = new ExecutionContext();
        ExecutionContext seenByEpilogue = null;
        var chapter = new DelegateChapter(_ => Either<Error, ExecutionContext>.Right(returnedInstance).AsTask());
        var sut = new ChaptersEnricher<ExecutionContext>(() => [], () =>
        [
            c =>
            {
                seenByEpilogue = c;
                return Either<Error, ExecutionContext>.Right(c).AsTask();
            }
        ]);

        var enriched = sut.Enrich([chapter]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsRight.ShouldBeTrue();
        seenByEpilogue.ShouldBeSameAs(returnedInstance);
    }

    [Test]
    public async Task Enrich_WhenIntroductionReturnsLeft_ChapterDoesNotRun()
    {
        var chapterRan = false;
        var chapter = new DelegateChapter(c =>
        {
            chapterRan = true;
            return Either<Error, ExecutionContext>.Right(c).AsTask();
        });
        var sut = new ChaptersEnricher<ExecutionContext>(
            () => [_ => Either<Error, ExecutionContext>.Left(Error.WithCode("introduction-failed")).AsTask()],
            () => []);

        var enriched = sut.Enrich([chapter]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("introduction-failed");
        chapterRan.ShouldBeFalse();
    }

    [Test]
    public async Task Enrich_WhenChapterReturnsLeft_EpilogueDoesNotRun()
    {
        var epilogueRan = false;
        var chapter = new DelegateChapter(_ => Either<Error, ExecutionContext>.Left(Error.WithCode("chapter-failed")).AsTask());
        var sut = new ChaptersEnricher<ExecutionContext>(
            () => [],
            () =>
            [
                c =>
                {
                    epilogueRan = true;
                    return Either<Error, ExecutionContext>.Right(c).AsTask();
                }
            ]);

        var enriched = sut.Enrich([chapter]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("chapter-failed");
        epilogueRan.ShouldBeFalse();
    }

    [Test]
    public async Task Enrich_WhenListsContainNullDelegates_IgnoresThem()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(() => [null, FirstIntroduction], () => [null]);

        var enriched = sut.Enrich([BuiltIn("FirstBuiltIn")]);

        var result = await ChapterSequence.Run(new ExecutionContext(), enriched);

        result.IsRight.ShouldBeTrue();
        var memory = result.Unwrap().ExecutionMemory;
        memory.Keys.ShouldBe(["FirstIntroduction", "FirstBuiltIn"]);
    }

    [Test]
    public void Enrich_WhenProviderDelegatesAreNull_ReturnsOriginalInstances()
    {
        var sut = new ChaptersEnricher<ExecutionContext>(null, null);
        var chapter = BuiltIn("FirstBuiltIn");

        var enriched = sut.Enrich([chapter]);

        enriched.Length.ShouldBe(1);
        enriched[0].ShouldBeSameAs(chapter);
    }

    private static IChapter<ExecutionContext> BuiltIn(string key)
        => new DelegateChapter(c => Either<Error, ExecutionContext>.Right(c.AddMemory(key, $"{key}Value")).AsTask());

    private sealed class DelegateChapter(Func<ExecutionContext, Task<Either<Error, ExecutionContext>>> forward) : IChapter<ExecutionContext>
    {
        public Task<Either<Error, ExecutionContext>> Forward(ExecutionContext context)
            => forward(context);
    }
}