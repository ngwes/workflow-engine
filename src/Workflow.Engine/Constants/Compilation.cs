using Microsoft.CodeAnalysis.CSharp;

namespace Workflow.Engine.Constants;

internal static class Compilation
{
    public static readonly CSharpParseOptions DefaultOptions
        = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp14);
}
