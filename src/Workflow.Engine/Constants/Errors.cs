using Workflow.Engine.Models;

namespace Workflow.Engine.Constants;

public static class Errors
{
    public static readonly string NoErrorFound = "No error found";

    public static readonly Error NotFoundPlotFileError = Error.WithCode("error-plot-file-not-found");
    public static readonly Error NotFoundSourceCodeFileError = Error.WithCode("error-source-code-file-not-found");

    public static readonly Error ErrorCompileRules = Error.WithCode("error-compile-rules");

    public static readonly Error GenericExceptionError = Error.WithCode("error-exception");

    public static readonly Error AmbiguousChapterError = Error.WithCode("error-ambiguous-chapter");
    public static readonly Error ChapterInstantiationError = Error.WithCode("error-chapter-instantiation");
    public static readonly Error InvalidReferenceError = Error.WithCode("error-invalid-reference");
}