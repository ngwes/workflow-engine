using System;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Enrichment;

public interface IChaptersEnricher<T> where T : new()
{
    IChapter<T>[] Enrich(IChapter<T>[] chapters);
}

public class ChaptersEnricher<T>(
    IntroductionsProvider<T> introductionProvider,
    EpiloguesProvider<T> epiloguesProvider) : IChaptersEnricher<T> where T : new()
{
    public IChapter<T>[] Enrich(
        IChapter<T>[] chapters)
    {
        var introductions = (introductionProvider?.Invoke() ?? [])
            .Where(introduction => introduction is not null)
            .Reverse()
            .ToArray();
        var epilogues = (epiloguesProvider?.Invoke() ?? [])
            .Where(epilogue => epilogue is not null)
            .ToArray();

        return chapters
            .Select(chapter => epilogues.Aggregate(
                introductions.Aggregate(chapter, (decorated, introduction) => new IntroductionDecoratorChapter<T>(decorated, introduction)),
                (decorated, epilogue) => new EpilogueDecoratorChapter<T>(decorated, epilogue)))
            .ToArray();
    }
}

public delegate Func<T, Task<Either<Error, T>>>[] IntroductionsProvider<T>();
public delegate Func<T, Task<Either<Error, T>>>[] EpiloguesProvider<T>();