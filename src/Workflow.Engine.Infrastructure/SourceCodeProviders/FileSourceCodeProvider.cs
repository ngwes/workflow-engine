using System;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.SourceCodeProvider;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Infrastructure.SourceCodeProviders;

public class FileSourceCodeProvider(IFileSystem fileSystem) : ISourceCodeProvider
{
    public Task<Either<Error, string[]>> Get(params string[] sourceCodesPaths)
        => (sourceCodesPaths ?? [])
        .Select(Get)
        .Map(Task.WhenAll)
        .MapAsync(_ => _.Traverse().AsTask());

    private async Task<Either<Error, string>> Get(string sourceCodePath)
    {
        try
        {
            if (!fileSystem.File.Exists(sourceCodePath))
            {
                return Either<Error, string>.Left(NotFoundSourceCodeFileError.WithMessage($"Source code file not found: {sourceCodePath}").WithContext(sourceCodePath));
            }

            return Either<Error, string>.Right(await fileSystem.File.ReadAllTextAsync(sourceCodePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Either<Error, string>.Left(UnreadableSourceCodeFileError.WithMessage($"Source code file is unreadable: {sourceCodePath}").WithContext(sourceCodePath).WithStackTrace(ex.ToString()));
        }
        catch (Exception ex)
        {
            return Either<Error, string>.Left(ex.ToError().WithContext(sourceCodePath));
        }
    }
}
