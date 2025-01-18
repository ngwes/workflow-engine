using System.Collections.Generic;
namespace Workflow.Engine.Models;

public class ExecutionContext
{
    public Dictionary<string, string> ExecutionMemory { get; set; } = new Dictionary<string, string>();
}
