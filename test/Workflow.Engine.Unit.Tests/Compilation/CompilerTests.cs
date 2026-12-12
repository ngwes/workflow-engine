using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Workflow.Engine.Chapters;
using Workflow.Engine.Compilation;
using Workflow.Engine.TestSupport;

namespace Workflow.Engine.Unit.Tests.Compilation;

internal class CompilerTests
{
    private Compiler _sut;

    [SetUp]
    public void SetUp()
    {
        _sut = new();
    }

    [Test]
    public async Task Get_ReturnsTheRightChapters_WhenThereAreNoErrors()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStep.cs"));
        var source2 = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStepSecond.cs"));

        var resultAssembly = _sut.Compile([source, source2], [typeof(ExecutionContext)]);

        resultAssembly.IsRight.ShouldBeTrue();
        using var compiled = resultAssembly.Unwrap();

        var steps = compiled.Assembly.ExportedTypes
                .Where(x => typeof(IChapter<ExecutionContext>).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract)
                .Select(Activator.CreateInstance)
                .Cast<IChapter<ExecutionContext>>()
                .ToList();

        var pipelineResult = await ChapterSequence.Run(new ExecutionContext(), steps);

        pipelineResult.IsRight.ShouldBeTrue();

        pipelineResult.Unwrap().ShouldBeEquivalentTo(new ExecutionContext().AddMemory("First", "FirstValue").AddMemory("Second", "SecondValue"));
    }

    [Test]
    public async Task Get_ReturnsAnError_WhenThereAreCompilationErrors()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStepWithErrors.cs"));

        var resultAssembly = _sut.Compile([source], [typeof(ExecutionContext)]);

        resultAssembly.IsLeft.ShouldBeTrue();
    }

    [Test]
    public void Compile_WhenSourceHasTwoErrors_ReportsAllInSourceOrder()
    {
        var result = _sut.Compile(["public class X { int a = \"s\"; void M(){ var b = undefinedThing; } }"], []);

        var msg = result.UnwrapLeft().Message;
        msg.IndexOf("CS0029").ShouldBeLessThan(msg.IndexOf("CS0103"));
        ((string[])result.UnwrapLeft().Context).Length.ShouldBe(2);
    }

    [Test]
    public void Compile_WhenSourcePathsGiven_MessageContainsFilePath()
    {
        var result = _sut.Compile(["public class X { int a = \"s\"; }"], [], ["chapters/bad.cs"]);

        result.UnwrapLeft().Message.ShouldContain("chapters/bad.cs");
    }

    [Test]
    public void Compile_WhenSourceUsesCSharp14FieldKeyword_Succeeds()
    {
        var result = _sut.Compile(["public class P { public string Name { get => field; set => field = value ?? \"\"; } }"], []);

        result.IsRight.ShouldBeTrue();
        result.Unwrap().Dispose();
    }

    [Test]
    public void Compile_ReturnsUniquelyNamedAssemblyInCollectibleContext()
    {
        using var compiled = _sut.Compile(["public class P { }"], []).Unwrap();

        compiled.Assembly.GetName().Name.ShouldStartWith("Workflow.Engine.Chapters.");
        AssemblyLoadContext.GetLoadContext(compiled.Assembly)!.IsCollectible.ShouldBeTrue();
    }

    [Test]
    public async Task Compile_ChapterTypesBindToHostInterfaces()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStep.cs"));

        using var compiled = _sut.Compile([source], [typeof(ExecutionContext)]).Unwrap();

        typeof(IChapter<ExecutionContext>).IsAssignableFrom(compiled.Assembly.GetType("Workflow.Engine.Infrastructure.Unit.Tests.Stubs.TestStep")).ShouldBeTrue();
    }

    [Test]
    public void Compile_WhenEngineIsLoadedInCustomLoadContext_ChapterTypesBindToThatCopy()
    {
        var source = """
            using System.Threading.Tasks;
            using TinyFp;
            using Workflow.Engine.Chapters;
            using Workflow.Engine.Models;

            public class PluginChapter : IChapter<object>
            {
                public Task<Either<Error, object>> Forward(object context)
                    => Task.FromResult(Either<Error, object>.Right(context));
            }
            """;
        var pluginHost = new PluginHostLoadContext(typeof(CompilerTests).Assembly.Location);
        IDisposable compiled = null;

        try
        {
            var engine = pluginHost.LoadFromAssemblyName(typeof(IChapter<>).Assembly.GetName());
            AssemblyLoadContext.GetLoadContext(engine).ShouldBeSameAs(pluginHost);

            var compiler = Activator.CreateInstance(engine.GetType("Workflow.Engine.Compilation.Compiler")!)!;
            var result = compiler.GetType().GetMethod("Compile")!.Invoke(compiler, [new[] { source }, Type.EmptyTypes, null])!;
            result.GetType().GetProperty("IsRight")!.GetValue(result).ShouldBe(true);
            compiled = (IDisposable)result.GetType().GetMethod("Unwrap", Type.EmptyTypes)!.Invoke(result, null)!;
            var assembly = (Assembly)compiled.GetType().GetProperty("Assembly")!.GetValue(compiled)!;
            var pluginChapterInterface = engine.GetType("Workflow.Engine.Chapters.IChapter`1")!.MakeGenericType(typeof(object));

            pluginChapterInterface.IsAssignableFrom(assembly.GetType("PluginChapter")).ShouldBeTrue();
        }
        finally
        {
            compiled?.Dispose();
            pluginHost.Unload();
        }
    }

    [Test]
    public void Compile_WhenDefaultContextHasAnotherVersionOfAReferencedLibrary_ChapterBindsToTheCompiledAgainstCopy()
    {
        var sharedName = $"CompilerTests.SharedLib.{Guid.NewGuid():N}";
        var sharedV1 = CompileLibrary(sharedName, "1.0.0.0", "namespace SharedLib; public class Foo { public int V => 1; }");
        var sharedV2 = CompileLibrary(sharedName, "2.0.0.0", "namespace SharedLib; public class Foo { public int W => 2; }");
        var pluginContextLibrary = CompileLibrary($"CompilerTests.PluginCtx.{Guid.NewGuid():N}", "1.0.0.0",
            "namespace PluginCtx; public class PCtx { public SharedLib.Foo Foo = new(); }",
            MetadataReference.CreateFromImage(sharedV2));

        // The host (Default) has its own v1 of the library; the plugin context has v2 and the context type.
        AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(sharedV1));
        var plugin = new AssemblyLoadContext("CompilerTests.Plugin", isCollectible: true);

        try
        {
            var pluginShared = plugin.LoadFromStream(new MemoryStream(sharedV2));
            var contextType = plugin.LoadFromStream(new MemoryStream(pluginContextLibrary)).GetType("PluginCtx.PCtx")!;

            using var compiled = _sut.Compile(["public static class Chapter { public static int Read(PluginCtx.PCtx context) => context.Foo.W; }"],
                                              [contextType, pluginShared.GetType("SharedLib.Foo")!]).Unwrap();

            compiled.Assembly.GetType("Chapter")!.GetMethod("Read")!.Invoke(null, [Activator.CreateInstance(contextType)]).ShouldBe(2);
        }
        finally
        {
            plugin.Unload();
        }
    }

    [Test]
    public void Compile_AfterDispose_LoadContextIsCollected()
    {
        var (weak, unloaded) = CompileAndDispose();

        unloaded.ShouldBeTrue();

        for (var i = 0; weak.IsAlive && i < 10; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        weak.IsAlive.ShouldBeFalse();
    }

    // Without an explicit Unload() a context starts unloading only when a GC finalizes it, so "unloaded" is read
    // right after Dispose, before any GC.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (WeakReference Weak, bool Unloaded) CompileAndDispose()
    {
        var source = File.ReadAllText(Path.Combine(".", "Stubs", "TestStep.cs"));
        var compiled = _sut.Compile([source], [typeof(ExecutionContext)]).Unwrap();
        var loadContext = AssemblyLoadContext.GetLoadContext(compiled.Assembly)!;
        var unloaded = false;
        loadContext.Unloading += _ => unloaded = true;
        var weak = new WeakReference(loadContext);

        compiled.Dispose();

        return (weak, unloaded);
    }

    private static byte[] CompileLibrary(string assemblyName, string version, string source, params MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText($"[assembly: System.Reflection.AssemblyVersion(\"{version}\")]{Environment.NewLine}{source}")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
             MetadataReference.CreateFromFile(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Runtime.dll")),
             .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        compilation.Emit(stream).Success.ShouldBeTrue();

        return stream.ToArray();
    }

    // A plugin host's context: it loads its own copy of Workflow.Engine and its dependencies by path (from the
    // test's deps.json); framework assemblies fall back to the Default context.
    private sealed class PluginHostLoadContext(string componentPath)
        : AssemblyLoadContext(name: "CompilerTests.PluginHost", isCollectible: true)
    {
        private readonly AssemblyDependencyResolver _resolver = new(componentPath);

        protected override Assembly Load(AssemblyName assemblyName)
            => _resolver.ResolveAssemblyToPath(assemblyName) is { } path ? LoadFromAssemblyPath(path) : null;
    }
}