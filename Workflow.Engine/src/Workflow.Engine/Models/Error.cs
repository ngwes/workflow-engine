namespace Workflow.Engine.Models;

public class Error
{
    public string Code { get; private set; }
    public string Message { get; private set; }
    public object Context { get; set; }

    private Error()
    {

    }

    public static Error WithCode(string code)
        => new()
        {
            Code = code,
            Message = string.Empty,
        };

    public Error WithMessage(string message)
        => new()
        {
            Code = Code,
            Message = message,
            Context = Context
        };
}
