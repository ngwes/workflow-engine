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
    IChapter<T>[] Enrich(IChapter<T>[] chapters);
}

public class ChaptersEnricher<T>(
    IntroductionsProvider<T> introductionProvider,
    EpiloguesProvider<T> epiloguesProvider) : IChaptersEnricher<T> where T : new()
{
    public IChapter<T>[] Enrich(
        IChapter<T>[] chapters)
        => chapters
        .Select(chapter => introductionProvider()
                            .Map(introductions => introductions
                                                    .Reverse()
                                                    .Skip(1)
                                                    .Fold(new IntroductionDecoratorChapter<T>(chapter, introductions
                                                                                                        .Reverse()
                                                                                                        .FirstOrDefault()),
                                                                                             (s, c) => new IntroductionDecoratorChapter<T>(s, c))))
        .Select(chapter => epiloguesProvider()
                            .Map(epilogues => epilogues
                                                .Skip(1)
                                                .Fold(new EpilogueDecoratorChapter<T>(chapter, epilogues
                                                                                                .FirstOrDefault()),
                                                                                     (s, c) => new EpilogueDecoratorChapter<T>(s, c))))
        .ToArray();
}

public delegate Func<T, Task<Either<Error, T>>>[] IntroductionsProvider<T>();
public delegate Func<T, Task<Either<Error, T>>>[] EpiloguesProvider<T>();