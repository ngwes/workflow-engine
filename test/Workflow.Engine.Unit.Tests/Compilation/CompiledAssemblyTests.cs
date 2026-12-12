using Shouldly;
using System.Runtime.Loader;
using Workflow.Engine.Compilation;

namespace Workflow.Engine.Unit.Tests.Compilation;

internal class CompiledAssemblyTests
{
    [Test]
    public void Dispose_UnloadsTheCollectibleLoadContextOnce()
    {
        var loadContext = new AssemblyLoadContext(name: null, isCollectible: true);
        var unloadings = 0;
        loadContext.Unloading += _ => unloadings++;
        var compiled = new CompiledAssembly(typeof(CompiledAssemblyTests).Assembly, loadContext);

        compiled.Dispose();
        compiled.Dispose();

        unloadings.ShouldBe(1);
    }

    [Test]
    public void Dispose_WithoutLoadContext_KeepsTheAssembly()
    {
        var compiled = new CompiledAssembly(typeof(CompiledAssemblyTests).Assembly);

        compiled.Dispose();

        compiled.Assembly.ShouldBeSameAs(typeof(CompiledAssemblyTests).Assembly);
    }
}
