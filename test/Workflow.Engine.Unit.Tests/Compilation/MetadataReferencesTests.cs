using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Workflow.Engine.Compilation;

namespace Workflow.Engine.Unit.Tests.Compilation;

internal class MetadataReferencesTests
{
    [Test]
    public void FromTypes_WhenTypeIsNull_ReturnsInvalidReference()
    {
        var result = MetadataReferences.FromTypes([null]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-invalid-reference");
    }

    [Test]
    public void FromTypes_WhenAssemblyIsDynamic_ReturnsInvalidReference()
    {
        var dynamicType = AssemblyBuilder
            .DefineDynamicAssembly(new AssemblyName("MetadataReferencesTests.Dynamic"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("MetadataReferencesTests.Dynamic")
            .DefineType("DynamicType")
            .CreateType();

        var result = MetadataReferences.FromTypes([dynamicType]);

        result.IsLeft.ShouldBeTrue();
        result.UnwrapLeft().Code.ShouldBe("error-invalid-reference");
        result.UnwrapLeft().Message.ShouldContain("DynamicType");
    }

    [Test]
    public void FromTypes_WhenAssemblyLoadedFromBytes_UsesInMemoryMetadata()
    {
        var assembly = Assembly.Load(CompileLibrary("public class InMemoryType { }"));
        assembly.Location.ShouldBeEmpty();

        var result = MetadataReferences.FromTypes([assembly.GetType("InMemoryType")]);

        result.IsRight.ShouldBeTrue();
    }

    [Test]
    public void FromTypes_WhenSameAssemblyTwice_ReturnsOneReference()
    {
        var result = MetadataReferences.FromTypes([typeof(string), typeof(int)]);

        result.Unwrap().Length.ShouldBe(1);
    }

    [Test]
    public void Defaults_HasNoDuplicateAssemblies()
    {
        MetadataReferences.Defaults.Unwrap().Select(reference => reference.Display).ShouldBeUnique();
    }

    private static byte[] CompileLibrary(string source)
    {
        var compilation = CSharpCompilation.Create(
            "MetadataReferencesTests.InMemory",
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.ShouldBeTrue();

        return stream.ToArray();
    }
}
