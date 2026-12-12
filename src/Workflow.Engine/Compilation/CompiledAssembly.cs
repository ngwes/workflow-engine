#nullable enable
using System;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace Workflow.Engine.Compilation;

public sealed class CompiledAssembly : IDisposable
{
    private AssemblyLoadContext? _loadContext;

    internal CompiledAssembly(Assembly assembly, AssemblyLoadContext loadContext)
    {
        Assembly = assembly;
        _loadContext = loadContext;
    }

    public Assembly Assembly { get; }

    public void Dispose()
    {
        try
        {
            Interlocked.Exchange(ref _loadContext, null)?.Unload();
        }
        catch
        {
            // An unload failure never replaces the run result.
        }
    }
}
