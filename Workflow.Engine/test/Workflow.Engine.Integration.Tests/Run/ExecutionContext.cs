using System.Collections.Generic;
using TinyFp.Extensions;

namespace Workflow.Engine.Integration.Tests.Run;

public class ExecutionContext
{
    public IReadOnlyDictionary<string, string> ExecutionMemory => _executionMemory;
    private Dictionary<string, string> _executionMemory { get; set; } = [];

    public ExecutionContext AddMemory(string key, string value)
        => this.Tee(__ => _executionMemory.Add(key, value));
}