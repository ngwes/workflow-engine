using System.Collections.Generic;
using TinyFp.Extensions;

namespace Workflow.Engine.Unit.Tests.Compilation;

public class ExecutionContext
{
    public IReadOnlyDictionary<string, string> ExecutionMemory => _executionMemory;
    private Dictionary<string, string> _executionMemory { get; set; } = [];
    private int _counter = 0;

    public ExecutionContext AddMemory(string key, string value)
        => this.Tee(__ => _executionMemory.Add(key, value));

    public ExecutionContext AddMemoryWithAutoincrement(string key, string value)
        => _executionMemory.ContainsKey(key)
        .ToOption(_ => !_)
        .Map(_ => AddMemory($"{key} {_counter}", value).Tee(_ => ++_counter))
        .OrElse(() => AddMemory(key, value));
}