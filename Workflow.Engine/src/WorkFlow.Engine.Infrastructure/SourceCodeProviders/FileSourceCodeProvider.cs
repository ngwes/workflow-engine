using System.IO.Abstractions;
using System.Text.Json;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.SourceCodeProvider;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Infrastructure.SourceCodeProviders;

public class FileSourceCodeProvider(IFileSystem fileSystem) : ISourceCodeProvider
{
    public Task<Either<Error, Plot>> Get(params string[] segments)
        => fileSystem.Path.Combine(segments)
        .ToEither(_ => _, _ => !fileSystem.Path.Exists(_), NotFoundSourceCodeFileError)
        .MapAsync(_ => fileSystem.File.ReadAllTextAsync(_))
        .MapAsync(_ => JsonSerializer.Deserialize<string[]>(_).AsTask())
        .MapAsync(_ => Plot.WithChapters(_).AsTask());
}
