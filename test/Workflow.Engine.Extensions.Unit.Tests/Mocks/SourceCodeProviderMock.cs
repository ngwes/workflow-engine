using NSubstitute;
using TinyFp;
using Workflow.Engine.Models;
using Workflow.Engine.SourceCodeProvider;

namespace Workflow.Engine.Extensions.Unit.Tests.Mocks;

internal class SourceCodeProviderMock : ISourceCodeProvider
{
    public static readonly ISourceCodeProvider SourceCodeProvider = Substitute.For<ISourceCodeProvider>();

    public Task<Either<Error, string[]>> Get(params string[] sourceCodesPaths)
        => SourceCodeProvider.Get(sourceCodesPaths);
}