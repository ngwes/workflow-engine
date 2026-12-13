using System;
using System.IO;
using System.IO.Abstractions;
using System.Text.Json;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Infrastructure.PlotProviders;

public class FilePlotProvider(IFileSystem fileSystem) : IPlotProvider
{
    public async Task<Either<Error, Plot>> Get(string plotPath)
    {
        try
        {
            if (!fileSystem.File.Exists(plotPath))
            {
                return Either<Error, Plot>.Left(NotFoundPlotFileError.WithMessage($"Plot file not found: {plotPath}").WithContext(plotPath));
            }

            var content = await fileSystem.File.ReadAllTextAsync(plotPath);
            var chapters = JsonSerializer.Deserialize<string[]>(content);

            return chapters is null
                ? Invalid(plotPath)
                : Either<Error, Plot>.Right(Plot.WithChapters(chapters));
        }
        catch (JsonException ex)
        {
            return Invalid(plotPath, ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Either<Error, Plot>.Left(UnreadablePlotFileError.WithMessage($"Plot file is unreadable: {plotPath}").WithContext(plotPath).WithStackTrace(ex.ToString()));
        }
        catch (Exception ex)
        {
            return Either<Error, Plot>.Left(ex.ToError().WithContext(plotPath));
        }
    }

    private static Either<Error, Plot> Invalid(string plotPath, Exception cause = null)
        => Either<Error, Plot>.Left(InvalidPlotFileError.WithMessage($"Plot file is invalid: {plotPath}").WithContext(plotPath).WithStackTrace(cause?.ToString() ?? string.Empty));
}
