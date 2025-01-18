namespace Workflow.Engine.Models;

public class Error
{
    public string Code { get; private set; }

    private Error()
    {

    }

    public static Error WithCode(string code)
        => new()
        {
            Code = code,
        };
}
