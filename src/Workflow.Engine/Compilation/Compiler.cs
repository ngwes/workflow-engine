#nullable enable
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using static Workflow.Engine.Constants.Compilation;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Compilation;

public interface ICompiler
{
    Either<Error, CompiledAssembly> Compile(string[] sources, Type[] externalTypes, string[]? sourcePaths = null);
}

public class Compiler : ICompiler
{
    public Either<Error, CompiledAssembly> Compile(string[] sources, Type[] externalTypes, string[]? sourcePaths = null)
    {
        try
        {
            var syntaxTrees = Parse(sources, sourcePaths);

            return References(externalTypes)
                .Map(references => CreateCompilation(syntaxTrees, references))
                .Bind(compilation => Emit(compilation, externalTypes));
        }
        catch (Exception ex)
        {
            return Either<Error, CompiledAssembly>.Left(ex.ToError());
        }
    }

    private static SyntaxTree[] Parse(string[] sources, string[]? sourcePaths)
        => [.. sources.Select((source, i) => SyntaxFactory.ParseSyntaxTree(SourceText.From(source),
                                                                            DefaultOptions,
                                                                            path: sourcePaths?[i] ?? $"source{i}.cs"))];

    // Roslyn merges references to the same assembly, so an external type from a default assembly is harmless.
    private static Either<Error, MetadataReference[]> References(Type[] externalTypes)
        => MetadataReferences.Defaults
        .Bind(defaults => MetadataReferences.FromTypes(externalTypes)
        .Map(external => defaults.Concat(external).ToArray()));

    private static CSharpCompilation CreateCompilation(SyntaxTree[] syntaxTrees, MetadataReference[] references)
        => CSharpCompilation.Create($"Workflow.Engine.Chapters.{Guid.NewGuid():N}",
                                    syntaxTrees,
                                    references,
                                    new CSharpCompilationOptions(
                                        OutputKind.DynamicallyLinkedLibrary,
                                        optimizationLevel: OptimizationLevel.Release,
                                        assemblyIdentityComparer: DesktopAssemblyIdentityComparer.Default));

    private static Either<Error, CompiledAssembly> Emit(CSharpCompilation compilation, Type[] externalTypes)
    {
        using var peStream = new MemoryStream();

        var result = compilation.Emit(peStream);

        if (!result.Success)
        {
            return Either<Error, CompiledAssembly>.Left(CompileError(result.Diagnostics));
        }

        peStream.Seek(0, SeekOrigin.Begin);

        return Either<Error, CompiledAssembly>.Right(Load(peStream, externalTypes));
    }

    private static Error CompileError(IEnumerable<Diagnostic> diagnostics)
    {
        string[] lines = [.. diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                                        .OrderBy(diagnostic => diagnostic.Location.SourceTree?.FilePath, StringComparer.Ordinal)
                                        .ThenBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                                        .Select(diagnostic => diagnostic.ToString())];

        return ErrorCompileRules.WithMessage(string.Join(Environment.NewLine, lines))
                                .WithContext(lines);
    }

    // A context that fails to load the assembly is unloaded at once, so nothing survives the call.
    private static CompiledAssembly Load(Stream peStream, Type[] externalTypes)
    {
        var loadContext = new ChaptersLoadContext(ReferencedAssemblies(externalTypes), Parents(externalTypes));

        try
        {
            return new CompiledAssembly(loadContext.LoadFromStream(peStream), loadContext);
        }
        catch
        {
            loadContext.Unload();
            throw;
        }
    }

    // Exactly the assemblies the compilation referenced: the defaults, then each external type's assembly.
    private static IEnumerable<Assembly> ReferencedAssemblies(Type[] externalTypes)
        => MetadataReferences.DefaultAssemblies.Concat(externalTypes.Select(type => type.Assembly));

    private static AssemblyLoadContext[] Parents(Type[] externalTypes)
        => [.. externalTypes.Select(type => type.Assembly)
                            .Prepend(typeof(IChapter<>).Assembly)
                            .Select(AssemblyLoadContext.GetLoadContext)
                            .OfType<AssemblyLoadContext>()
                            .Distinct()];
}
