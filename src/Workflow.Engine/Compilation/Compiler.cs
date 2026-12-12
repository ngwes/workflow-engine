using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Models;
using static TinyFp.Extensions.Functional;
using static Workflow.Engine.Constants.Compilation;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Compilation;

public interface ICompiler
{
    Either<Error, Assembly> Compile(string[] source, MetadataReference[] externalMetadataReference);
}

public class Compiler : ICompiler
{
    public Either<Error, Assembly> Compile(string[] source, MetadataReference[] externalMetadataReference)
    => Using(new MemoryStream(),
            peStream => GenerateCode(source, externalMetadataReference)
                            .Bind(compilation => compilation
                                .Emit(peStream)
                                .ToOption(_ => _.Success)
                                .Match(HandleCompilingError,
                                        () => peStream.Tee(_ => _.Seek(0, SeekOrigin.Begin))
                                              .Map(_ => _.ToArray())
                                              .Map(_ => Assembly.Load(_))
                                              .Map(_ => Prelude.Right<Error, Assembly>(_)))));

    private static Either<Error, Assembly> HandleCompilingError(EmitResult emitResult)
        => ErrorCompileRules.WithMessage(emitResult
                                         .Diagnostics
                                         .FirstOrDefault(diagnostic => diagnostic.IsWarningAsError ||
                                                                       diagnostic.Severity == DiagnosticSeverity.Error)
                                         .ToOption()
                                         .Map(_ => _.GetMessage())
                                         .OrElse(NoErrorFound));

    private static Either<Error, CSharpCompilation> GenerateCode(string[] source, MetadataReference[] externalMetadataReference)
    {
        var defaults = MetadataReferences.Defaults;

        if (defaults.IsLeft)
        {
            return Either<Error, CSharpCompilation>.Left(defaults.UnwrapLeft());
        }

        var syntaxTrees = source
            .Select(_ => SourceText.From(_))
            .Select(_ => SyntaxFactory.ParseSyntaxTree(_, DefaultOptions));

        return Either<Error, CSharpCompilation>.Right(
            CSharpCompilation.Create(null,
                                     syntaxTrees,
                                     [.. defaults.Unwrap(), .. externalMetadataReference],
                                     new CSharpCompilationOptions(
                                         OutputKind.DynamicallyLinkedLibrary,
                                         optimizationLevel: OptimizationLevel.Release,
                                         assemblyIdentityComparer: DesktopAssemblyIdentityComparer.Default)));
    }
}
