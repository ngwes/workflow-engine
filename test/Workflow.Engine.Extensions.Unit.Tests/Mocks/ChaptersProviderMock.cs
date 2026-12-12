using NSubstitute;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Models;

namespace Workflow.Engine.Extensions.Unit.Tests.Mocks;

internal class ChaptersProviderMock<T> : IChaptersProvider<T> where T : new()
{
    public static readonly IChaptersProvider<T> ChaptersProvider = Substitute.For<IChaptersProvider<T>>();

    public Task<Either<Error, LoadedChapters<T>>> Get(string plotPath, IChapter<T>[] builtInChapters, Type[] externalTypes, params string[] sourceCodePaths)
        => ChaptersProvider.Get(plotPath, builtInChapters, externalTypes, sourceCodePaths);
}