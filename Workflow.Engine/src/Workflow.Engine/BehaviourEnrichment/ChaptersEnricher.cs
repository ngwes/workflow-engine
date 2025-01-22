using System;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Enrichment;

public interface IChaptersEnricher<T> where T : new()
{
    IChapter<T>[] Enrich();
}

public class ChaptersEnricher<T>(
    IChapter<T>[] chapters,
    Func<T, Task<Either<Error, T>>>[] introductions,
    Func<T, Task<Either<Error, T>>>[] epilogues) : IChaptersEnricher<T> where T : new()
{
    public IChapter<T>[] Enrich()
        => chapters
        .Select(chapter => introductions
                            .Reverse()
                            .Skip(1)
                            .Fold(new IntroductionDecoratorChapter<T>(chapter, introductions
                                                                                .Reverse()
                                                                                .FirstOrDefault()),
                                                                     (s, c) => new IntroductionDecoratorChapter<T>(s, c)))
        .Select(chapter => epilogues
                            .Skip(1)
                            .Fold(new EpilogueDecoratorChapter<T>(chapter, epilogues
                                                                            .FirstOrDefault()),
                                                                 (s, c) => new EpilogueDecoratorChapter<T>(s, c)))
        .ToArray();
}