using System.Diagnostics.CodeAnalysis;

namespace Workflow.Engine.Models;

[ExcludeFromCodeCoverage]
public class Error
{
    public string Code { get; private set; }
    public string Message { get; private set; }
    public object Context { get; private set; }
    public string StackTrace { get; private set; }

    private Error()
    {

    }

    public static Error WithCode(string code)
        => new()
        {
            Code = code,
            Message = string.Empty,
            StackTrace = string.Empty
        };

    public Error WithMessage(string message)
        => new()
        {
            Code = Code,
            Message = message,
            Context = Context,
            StackTrace = StackTrace
        };

    public Error WithContext(object context)
        => new()
        {
            Code = Code,
            Message = Message,
            Context = context,
            StackTrace = StackTrace
        };

    public Error WithStackTrace(string stackTrace)
        => new()
        {
            Code = Code,
            Message = Message,
            Context = Context,
            StackTrace = stackTrace
        };
}
