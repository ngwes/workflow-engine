using Workflow.Engine.Models;

namespace Workflow.Engine.Constants;

public static class Errors
{
    public static readonly string NoErrorFound = "No error found";

    public static readonly Error NotFoundPlotError = Error.WithCode("error-plot-not-found");

    public static readonly Error ErrorCompileRules = Error.WithCode("error-compile-rules");
}