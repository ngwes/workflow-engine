using Microsoft.CodeAnalysis;
using System;
using System.Linq;

namespace Workflow.Engine.Extensions;

internal static class TypesExtensions
{
    internal static MetadataReference[] ToMetadataReferences(this Type[] types)
        => [.. types.Select(t => MetadataReference.CreateFromFile(t.Assembly.Location)).ToList()];
}