using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.Loader;
using TinyFp;
using Workflow.Engine.Compilation;
using Workflow.Engine.Models;

namespace Workflow.Engine.Integration.Tests;

// Wraps a compiler and records every load context it creates. A context is held only weakly,
// so recording it never keeps it alive.
internal sealed class TrackingCompiler(ICompiler inner) : ICompiler
{
    private readonly ConcurrentQueue<TrackedLoadContext> _loadContexts = new();

    public IReadOnlyCollection<TrackedLoadContext> LoadContexts => _loadContexts;

    public Either<Error, CompiledAssembly> Compile(string[] sources, Type[] externalTypes, string[] sourcePaths = null)
    {
        var result = inner.Compile(sources, externalTypes, sourcePaths);

        if (result.IsRight)
        {
            _loadContexts.Enqueue(new TrackedLoadContext(AssemblyLoadContext.GetLoadContext(result.Unwrap().Assembly)!));
        }

        return result;
    }

    internal sealed class TrackedLoadContext
    {
        private volatile bool _unloaded;

        public TrackedLoadContext(AssemblyLoadContext loadContext)
        {
            Name = loadContext.Name;
            Reference = new WeakReference(loadContext);
            loadContext.Unloading += _ => _unloaded = true;
        }

        public string Name { get; }

        public WeakReference Reference { get; }

        // True once the context starts unloading. Without an explicit Unload() that only happens when a GC
        // finalizes the context, so tests read it before any GC.
        public bool Unloaded => _unloaded;
    }
}
