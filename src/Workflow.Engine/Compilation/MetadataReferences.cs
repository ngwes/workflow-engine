using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Metadata;
using System.Text.Json;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Compilation;

internal static class MetadataReferences
{
    private static readonly Lazy<Assembly[]> DefaultAssemblyList = new(() => [.. LoadDefaultAssemblies().Distinct()]);
    private static readonly Lazy<Either<Error, MetadataReference[]>> DefaultReferences = new(LoadDefaults);

    internal static Either<Error, MetadataReference[]> Defaults => DefaultReferences.Value;

    // The assemblies behind Defaults. Read it only once Defaults is Right.
    internal static IReadOnlyList<Assembly> DefaultAssemblies => DefaultAssemblyList.Value;

    internal static unsafe Either<Error, MetadataReference> FromAssembly(Assembly assembly)
    {
        if (assembly.IsDynamic)
        {
            return Either<Error, MetadataReference>.Left(
                InvalidReferenceError.WithMessage(
                    $"Assembly '{assembly.GetName().Name}' cannot be referenced: it is dynamic"));
        }

        if (!string.IsNullOrEmpty(assembly.Location))
        {
            return Either<Error, MetadataReference>.Right(MetadataReference.CreateFromFile(assembly.Location));
        }

        if (assembly.TryGetRawMetadata(out byte* blob, out int length))
        {
            return Either<Error, MetadataReference>.Right(
                AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((IntPtr)blob, length)).GetReference());
        }

        return Either<Error, MetadataReference>.Left(
            InvalidReferenceError.WithMessage(
                $"Assembly '{assembly.GetName().Name}' cannot be referenced: it has neither a file location nor raw metadata"));
    }

    internal static Either<Error, MetadataReference[]> FromTypes(IEnumerable<Type> types)
    {
        var references = new List<MetadataReference>();
        var assemblies = new HashSet<Assembly>();

        foreach (var type in types)
        {
            if (type is null)
            {
                return Either<Error, MetadataReference[]>.Left(
                    InvalidReferenceError.WithMessage("externalTypes contains a null element"));
            }

            if (!assemblies.Add(type.Assembly))
            {
                continue;
            }

            var reference = FromAssembly(type.Assembly);

            if (reference.IsLeft)
            {
                return Either<Error, MetadataReference[]>.Left(
                    InvalidReferenceError.WithMessage($"{type.FullName}: {reference.UnwrapLeft().Message}"));
            }

            references.Add(reference.Unwrap());
        }

        return Either<Error, MetadataReference[]>.Right([.. references]);
    }

    private static Either<Error, MetadataReference[]> LoadDefaults()
    {
        try
        {
            var references = new List<MetadataReference>();

            foreach (var assembly in DefaultAssemblies)
            {
                var reference = FromAssembly(assembly);

                if (reference.IsLeft)
                {
                    return Either<Error, MetadataReference[]>.Left(reference.UnwrapLeft());
                }

                references.Add(reference.Unwrap());
            }

            return Either<Error, MetadataReference[]>.Right([.. references]);
        }
        catch (Exception ex)
        {
            return Either<Error, MetadataReference[]>.Left(ex.ToError());
        }
    }

    private static IEnumerable<Assembly> LoadDefaultAssemblies()
        => [
            typeof(object).Assembly,
            typeof(Enumerable).Assembly,
            typeof(IChapter<>).Assembly,
            typeof(Unit).Assembly,
            typeof(JsonSerializer).Assembly,
            typeof(BlockExpression).Assembly,
            typeof(Console).Assembly,
            typeof(TypeConverter).Assembly,
            typeof(INotifyCollectionChanged).Assembly,
            Assembly.Load(new AssemblyName("netstandard")),
            Assembly.Load(new AssemblyName("System.Runtime")),
            Assembly.Load(new AssemblyName("System.Collections"))
        ];
}
