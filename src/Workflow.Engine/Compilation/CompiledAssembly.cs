#nullable enable
using System;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace Workflow.Engine.Compilation;

public sealed class CompiledAssembly : IDisposable
{
    private AssemblyLoadContext? _loadContext;

    // loadContext is the context to unload on Dispose; a non-collectible one is never unloaded.
    public CompiledAssembly(Assembly assembly, AssemblyLoadContext? loadContext = null)
    {
        Assembly = assembly;
        _loadContext = loadContext;
    }

    public Assembly Assembly { get; }

    public void Dispose()
    {
        try
        {
            if (Interlocked.Exchange(ref _loadContext, null) is { IsCollectible: true } loadContext)
            {
                loadContext.Unload();
            }
        }
        catch
        {
            // An unload failure never replaces the run result.
        }
    }
}
