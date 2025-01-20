using System.IO.Abstractions;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.SourceCodeProvider;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Infrastructure.SourceCodeProviders;

public class FileSourceCodeProvider(IFileSystem fileSystem) : ISourceCodeProvider
{
    public Task<Either<Error, string[]>> Get(params string[] sourceCodesPaths)
        => sourceCodesPaths
        .Select(Get)
        .Map(Task.WhenAll)
        .MapAsync(_ => _.Traverse().AsTask());

    private Task<Either<Error, string>> Get(string sourceCodePath)
        => sourceCodePath
        .ToEither(_ => _, _ => !fileSystem.Path.Exists(_), NotFoundSourceCodeFileError)
        .MapAsync(_ => fileSystem.File.ReadAllTextAsync(_));
}