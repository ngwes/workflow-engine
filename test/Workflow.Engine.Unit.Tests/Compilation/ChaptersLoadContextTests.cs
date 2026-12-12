using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using Workflow.Engine.Compilation;

namespace Workflow.Engine.Unit.Tests.Compilation;

internal class ChaptersLoadContextTests
{
    [Test]
    public void Load_WhenSeveralParentsHaveTheAssembly_ReturnsTheFirstParentsCopy()
    {
        var library = CompileLibrary("ChaptersLoadContextTests.Shared");
        var first = new AssemblyLoadContext(name: null, isCollectible: true);
        var second = new AssemblyLoadContext(name: null, isCollectible: true);
        ChaptersLoadContext sut = null;

        try
        {
            second.LoadFromStream(new MemoryStream(library));
            var firstCopy = first.LoadFromStream(new MemoryStream(library));
            sut = new ChaptersLoadContext([], [first, second]);

            sut.LoadFromAssemblyName(new AssemblyName("ChaptersLoadContextTests.Shared")).ShouldBeSameAs(firstCopy);
        }
        finally
        {
            sut?.Unload();
            first.Unload();
            second.Unload();
        }
    }

    [Test]
    public void Load_WhenParentLoadsTheAssemblyAfterAnEarlierLookup_ReturnsTheParentsCopy()
    {
        var parent = new AssemblyLoadContext(name: null, isCollectible: true);
        ChaptersLoadContext sut = null;

        try
        {
            var early = parent.LoadFromStream(new MemoryStream(CompileLibrary("ChaptersLoadContextTests.Early")));
            sut = new ChaptersLoadContext([], [parent]);
            sut.LoadFromAssemblyName(new AssemblyName("ChaptersLoadContextTests.Early")).ShouldBeSameAs(early);

            var late = parent.LoadFromStream(new MemoryStream(CompileLibrary("ChaptersLoadContextTests.Late")));

            sut.LoadFromAssemblyName(new AssemblyName("ChaptersLoadContextTests.Late")).ShouldBeSameAs(late);
        }
        finally
        {
            sut?.Unload();
            parent.Unload();
        }
    }

    private static byte[] CompileLibrary(string assemblyName)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText("public class Marker { }")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.ShouldBeTrue();

        return stream.ToArray();
    }
}
