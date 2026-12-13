#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace Workflow.Engine.Compilation;

// Collectible context for one compiled chapters assembly. Its references resolve first to exactly the
// assemblies the compilation referenced, so compile time and run time agree on every copy (the host's
// IChapter<T>, its context types, and their libraries). Anything else goes to the parents.
// The field initializers run before the base constructor, so if they throw no context is created.
internal sealed class ChaptersLoadContext(IEnumerable<Assembly> referencedAssemblies, IReadOnlyList<AssemblyLoadContext> parents)
    : AssemblyLoadContext(name: $"Workflow.Engine.Chapters.{Guid.NewGuid():N}", isCollectible: true)
{
    private readonly Dictionary<string, Assembly> _referencedAssemblies = ByName(referencedAssemblies);
    private readonly IReadOnlyList<AssemblyLoadContext> _parents = parents;
    private readonly LoadedAssemblies[] _parentAssemblies = [.. parents.Select(parent => new LoadedAssemblies(parent))];

    protected override Assembly? Load(AssemblyName assemblyName)
        => FromReferencedAssemblies(assemblyName) ?? FromParentAssemblies(assemblyName) ?? FromNonDefaultParents(assemblyName);

    private Assembly? FromReferencedAssemblies(AssemblyName assemblyName)
        => _referencedAssemblies.GetValueOrDefault(assemblyName.Name ?? string.Empty);

    // Keyed by simple name, case-insensitive (as AssemblyName.ReferenceMatchesDefinition); for a repeated name
    // the first one wins. The map is read-only after construction, so concurrent lookups are safe.
    private static Dictionary<string, Assembly> ByName(IEnumerable<Assembly> assemblies)
    {
        var byName = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        foreach (var assembly in assemblies)
        {
            byName.TryAdd(assembly.GetName().Name ?? string.Empty, assembly);
        }

        return byName;
    }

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
