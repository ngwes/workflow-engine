#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace Workflow.Engine.Compilation;

// Collectible context for one compiled chapters assembly. Its references resolve to the assemblies
// the host already uses, so compiled chapter types bind to the host's IChapter<T> and context types.
internal sealed class ChaptersLoadContext : AssemblyLoadContext
{
    private readonly IReadOnlyList<AssemblyLoadContext> _parents;

    public ChaptersLoadContext(IReadOnlyList<AssemblyLoadContext> parents)
        : base(name: $"Workflow.Engine.Chapters.{Guid.NewGuid():N}", isCollectible: true)
    {
        _parents = parents;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
        => FromParentAssemblies(assemblyName) ?? FromNonDefaultParents(assemblyName);

    private Assembly? FromParentAssemblies(AssemblyName assemblyName)
        => _parents.SelectMany(parent => parent.Assemblies)
                   .FirstOrDefault(assembly => AssemblyName.ReferenceMatchesDefinition(assemblyName, assembly.GetName()));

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
}
