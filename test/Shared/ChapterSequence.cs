using System.Collections.Generic;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.TestSupport;

internal static class ChapterSequence
{
    internal static async Task<Either<Error, T>> Run<T>(T seed, IEnumerable<IChapter<T>> chapters) where T : new()
    {
        var current = seed;

        foreach (var chapter in chapters)
        {
            var result = await chapter.Forward(current);

            if (result.IsLeft)
            {
                return result;
            }

            current = result.Unwrap();
        }

        return Either<Error, T>.Right(current);
    }
}
