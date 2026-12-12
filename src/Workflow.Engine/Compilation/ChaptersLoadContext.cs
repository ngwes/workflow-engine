#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace Workflow.Engine.Compilation;

// Collectible context for one compiled chapters assembly. Its references resolve to the assemblies
// the host already uses, so compiled chapter types bind to the host's IChapter<T> and context types.
internal sealed class ChaptersLoadContext : AssemblyLoadContext
{
    private readonly IReadOnlyList<AssemblyLoadContext> _parents;
    private readonly LoadedAssemblies[] _parentAssemblies;

    public ChaptersLoadContext(IReadOnlyList<AssemblyLoadContext> parents)
        : base(name: $"Workflow.Engine.Chapters.{Guid.NewGuid():N}", isCollectible: true)
    {
        _parents = parents;
        _parentAssemblies = [.. parents.Select(parent => new LoadedAssemblies(parent))];
    }

    protected override Assembly? Load(AssemblyName assemblyName)
        => FromParentAssemblies(assemblyName) ?? FromNonDefaultParents(assemblyName);

    private Assembly? FromParentAssemblies(AssemblyName assemblyName)
        => _parentAssemblies.Select(parentAssemblies => parentAssemblies.Find(assemblyName))
                            .FirstOrDefault(assembly => assembly is not null);

    private Assembly? FromNonDefaultParents(AssemblyName assemblyName)
    {
        foreach (var parent in _parents.Where(parent => parent != Default))
        {
            try
            {
                return parent.LoadFromAssemblyName(assemblyName);
            }
            catch (FileNotFoundException)
            {
            }
        }

        // null falls back to the Default context.
        return null;
    }

    // The assemblies one parent has loaded, keyed by simple name, case-insensitive: the same match as
    // AssemblyName.ReferenceMatchesDefinition. A parent can load more assemblies later, so a miss re-reads
    // the parent's assemblies before answering; GetName() runs once per assembly.
    private sealed class LoadedAssemblies(AssemblyLoadContext parent)
    {
        private readonly Dictionary<string, Assembly> _byName = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Assembly> _indexed = [];
        private readonly Lock _lock = new();

        public Assembly? Find(AssemblyName assemblyName)
        {
            var name = assemblyName.Name ?? string.Empty;

            lock (_lock)
            {
                if (_byName.TryGetValue(name, out var assembly))
                {
                    return assembly;
                }

                foreach (var loaded in parent.Assemblies)
                {
                    if (_indexed.Add(loaded))
                    {
                        _byName.TryAdd(loaded.GetName().Name ?? string.Empty, loaded);
                    }
                }

                return _byName.GetValueOrDefault(name);
            }
        }
    }
}
