using Shouldly;
using System;
using System.IO;
using System.Linq;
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

        var steps = resultAssembly.Unwrap().Assembly.ExportedTypes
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
    }

    [Test]
    public void Compile_ReturnsUniquelyNamedAssemblyInCollectibleContext()
    {
        var result = _sut.Compile(["public class P { }"], []);

        result.Unwrap().Assembly.GetName().Name.ShouldStartWith("Workflow.Engine.Chapters.");
        AssemblyLoadContext.GetLoadContext(result.Unwrap().Assembly)!.IsCollectible.ShouldBeTrue();
    }

    [Test]
    public async Task Compile_ChapterTypesBindToHostInterfaces()
    {
        var source = await File.ReadAllTextAsync(Path.Combine(".", "Stubs", "TestStep.cs"));

        var result = _sut.Compile([source], [typeof(ExecutionContext)]);

        typeof(IChapter<ExecutionContext>).IsAssignableFrom(result.Unwrap().Assembly.GetType("Workflow.Engine.Infrastructure.Unit.Tests.Stubs.TestStep")).ShouldBeTrue();
    }

    [Test]
    public void Compile_AfterDispose_LoadContextIsCollected()
    {
        var weak = CompileAndDispose();

        for (var i = 0; weak.IsAlive && i < 10; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        weak.IsAlive.ShouldBeFalse();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference CompileAndDispose()
    {
        var source = File.ReadAllText(Path.Combine(".", "Stubs", "TestStep.cs"));
        var compiled = _sut.Compile([source], [typeof(ExecutionContext)]).Unwrap();
        var weak = new WeakReference(AssemblyLoadContext.GetLoadContext(compiled.Assembly));

        compiled.Dispose();

        return weak;
    }
}