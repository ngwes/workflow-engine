# Workflow.Engine

A small .NET 8 library that **compiles C# workflow steps at runtime and runs them as a functional pipeline**.

You write each step (a *chapter*) as a plain C# class in a `.cs` file. You list the chapters to run, in order, in a JSON *plot* file. At runtime the engine:

1. loads the source files,
2. compiles them in memory with Roslyn,
3. instantiates the chapters,
4. runs the ones named in the plot, in plot order, over a shared context object.

Errors are values, not exceptions: every run returns `Either<Error, T>` (from [TinyFp](https://www.nuget.org/packages/tiny-fp)). The steps are chained with [PipelineFp](https://www.nuget.org/packages/pipeline-fp).

This lets you change a workflow (add, remove or reorder steps, or edit their logic) by editing files, with no redeploy.

## Packages

| Package | Contents |
|---|---|
| `Workflow.Engine` | Core: `IChapter<T>`, `Plot`, `Error`, `ICompiler`/`Compiler`, `IChaptersProvider<T>`/`ChaptersProvider<T>`, `IRunner<T>`/`Runner<T>`, introduction/epilogue enrichment. |
| `Workflow.Engine.Infrastructure` | File-based providers built on `System.IO.Abstractions`: `FilePlotProvider` and `FileSourceCodeProvider`. |
| `Workflow.Engine.Extensions` | `IServiceCollection` registration helpers for `Microsoft.Extensions.DependencyInjection`. |

```bash
dotnet add package Workflow.Engine
dotnet add package Workflow.Engine.Infrastructure
dotnet add package Workflow.Engine.Extensions
```

All packages target `net8.0`.

## Concepts

| Term | Meaning |
|---|---|
| **Context** (`T`) | A user-defined class with a public parameterless constructor (`where T : new()`). The runner creates one with `new T()` per run and passes it through every chapter. |
| **Chapter** | A class implementing `IChapter<T>`, which has one method: `Task<Either<Error, T>> Forward(T context)`. |
| **Built-in chapter** | A chapter compiled into your application and passed to the runner as an instance. |
| **Compiled chapter** | A chapter whose source is loaded from a file and compiled at runtime. |
| **Plot** | An ordered list of chapter **class names** (simple name, no namespace, case-sensitive). It decides which chapters run and in what order. |
| **Error** | An immutable model with `Code`, `Message`, `Context` and `StackTrace`, built fluently: `Error.WithCode("x").WithMessage("...")`. |

## Quick start

### 1. Define a context

```csharp
namespace MyApp;

public class OrderContext
{
    public Dictionary<string, string> Memory { get; } = [];
}
```

### 2. Write a chapter as a source file (`chapters/ValidateOrder.cs`)

```csharp
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;
using MyApp;

namespace MyApp.Chapters;

public class ValidateOrder : IChapter<OrderContext>
{
    public Task<Either<Error, OrderContext>> Forward(OrderContext context)
    {
        context.Memory["Validated"] = "true";
        return Either<Error, OrderContext>.Right(context).AsTask();
    }
}
```

A compiled chapter must meet these rules:

- It is `public`, non-abstract, and has a public parameterless constructor. It is created with `Activator.CreateInstance`.
- It declares its own `using` directives, because no implicit or global usings are added.
- It is parsed as **C# 12**.
- It can reference only the default assemblies (see [Compilation references](#compilation-references)) plus the assemblies of the types you pass as `externalTypes`.

### 3. Write the plot (`plot.json`)

```json
[
  "ValidateOrder",
  "ChargePayment"
]
```

### 4. Register and run

```csharp
using Microsoft.Extensions.DependencyInjection;
using Workflow.Engine.Extensions.Initialization;
using Workflow.Engine.Run;

var services = new ServiceCollection();
services.AddFileScopedWorkflowEngine<OrderContext>();

var provider = services.BuildServiceProvider();
var runner = provider.GetRequiredService<IRunner<OrderContext>>();

var result = await runner.Run(
    "plot.json",
    [new ChargePayment()],          // built-in chapters (optional overload)
    [typeof(OrderContext)],         // external types: their assemblies are referenced by the compiler
    "chapters/ValidateOrder.cs");   // params: source files to compile

if (result.IsRight)
{
    OrderContext ctx = result.Unwrap();
}
else
{
    var error = result.UnwrapLeft();
    Console.WriteLine($"{error.Code}: {error.Message}");
}
```

`IRunner<T>` has two overloads:

```csharp
Task<Either<Error, T>> Run(string plotPath, IChapter<T>[] builtInChapters, Type[] externalTypes, params string[] sourceCodePaths);
Task<Either<Error, T>> Run(string plotPath, Type[] externalTypes, params string[] sourceCodePaths); // no built-ins
```

> Always pass the context type (and any other type your chapter sources use) in `externalTypes`. Without it, the runtime compilation cannot resolve them.

## How a run works

```
Runner.Run
 └─ ChaptersProvider.Get                 (short-circuits on the first Left)
     1. ISourceCodeProvider.Get(paths)   → C# source strings
     2. IPlotProvider.Get(plotPath)      → Plot
     3. ICompiler.Compile(sources, refs) → in-memory Assembly
     4. exported IChapter<T> types → instances
        ∪ built-in chapters
        → keep only names in the plot → order by plot position
 └─ Pipeline<T>.Given(new T()).Flow(chapters, onError: ErrorChapter, onException: ExceptionChapter)
```

Selection rules:

- Chapters are matched against the plot by `GetType().Name`.
- A name in the plot that matches no compiled or built-in chapter is **silently skipped**.
- Compiled or built-in chapters that are not named in the plot never run.
- Compiled and built-in chapters mix freely. Only the plot order counts.

## Error handling

| Situation | Result |
|---|---|
| Plot file missing | `Left`, code `error-plot-file-not-found` |
| Source file missing | `Left`, code `error-source-code-file-not-found` |
| Compilation fails | `Left`, code `error-compile-rules`. `Message` holds one of the compiler errors. |
| A chapter returns `Left(error)` | `Left(error)`, with `Context` set to the context instance created for the run (overwriting any `Context` the chapter set) |
| A chapter throws | `Left`, code `error-exception`, with the exception's `Message` and `StackTrace`, and `Context` set to the context instance created for the run |

The error codes are exposed as constants in `Workflow.Engine.Constants.Errors`.

> The `Context` attached to an error is the instance passed to the first chapter. It reflects the state at the point of failure only if chapters mutate that instance in place, rather than returning a new one.

## Introductions and epilogues (enrichment)

You can wrap **every** chapter with cross-cutting steps, such as logging, auditing or guards. There are two kinds:

- *Introductions* run before each chapter.
- *Epilogues* run after each chapter.

```csharp
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Enrichment;

IntroductionsProvider<OrderContext> intros = () => [LogStart, CheckQuota];
EpiloguesProvider<OrderContext> epilogues  = () => [LogEnd];

var enricher = new ChaptersEnricher<OrderContext>(intros, epilogues);
IChaptersProvider<OrderContext> chaptersProvider =
    new ChaptersProviderEnricher<OrderContext>(
        new ChaptersProvider<OrderContext>(plotProvider, sourceCodeProvider, new Compiler()),
        enricher);

var runner = new Runner<OrderContext>(chaptersProvider);
```

How enrichment behaves:

- The execution order for each chapter is `LogStart → CheckQuota → chapter → LogEnd`.
- If an introduction returns `Left`, the chapter does not run.
- An epilogue runs only if the chapter succeeded.
- The decorators pass on the **original** context instance, not the value returned by the previous step. State should therefore flow by mutating the context, which must be a reference type.
- The DI helpers do not register enrichment, so you wire it yourself as shown above.

## Dependency injection

Namespace: `Workflow.Engine.Extensions.Initialization`. Every registration is a **singleton**.

| Method | Registers |
|---|---|
| `AddWorkflowEngine<T>()` | `ICompiler`, `IFileSystem` (real file system), `IChaptersProvider<T>` and `IRunner<T>`. You must register an `IPlotProvider` and an `ISourceCodeProvider` yourself. |
| `AddFileScopedWorkflowEngine<T>()` | The engine, plus `FilePlotProvider` and `FileSourceCodeProvider` |
| `AddCustomScopedWorkflowEngine<T>(plotProvider, sourceCodeProvider)` | The engine, plus your provider instances |
| `AddFilePlotProvider()` / `AddFileSourceCodeProvider()` | The file-based providers only |
| `AddCustomPlotProvider(p)` / `AddCustomSourceCodeProvider(s)` | Your provider instances only |

## Custom providers

You can load plots and sources from anywhere (a database, blob storage, HTTP) by implementing:

```csharp
public interface IPlotProvider
{
    Task<Either<Error, Plot>> Get(string plotPath);
}

public interface ISourceCodeProvider
{
    Task<Either<Error, string[]>> Get(params string[] sourceCodesPaths);
}
```

Build plots with `Plot.WithChapters(string[])` or `plot.WithChapter(string)`.

## Compilation references

Compiled chapters can use these assemblies out of the box:

- the BCL core (`System.Runtime`, `netstandard`, `System.Collections`, LINQ, `System.Linq.Expressions`, `System.ComponentModel.TypeConverter`, `System.ObjectModel`)
- `System.Console`
- `System.Text.Json`
- TinyFp, PipelineFp and `Workflow.Engine`

Every other assembly must be brought in by passing one of its types in `externalTypes`. Every call to `Run` recompiles the sources and loads a new assembly with `Assembly.Load(byte[])`, which cannot be unloaded. Keep this in mind for long-running processes that run workflows often.

## Building and testing

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

The repository contains these test projects:

- `test/Workflow.Engine.Unit.Tests`: the compiler and the enricher
- `test/Workflow.Engine.Integration.Tests`: the runner and the chapters provider, end-to-end over a `MockFileSystem`
- `test/Workflow.Engine.Infrastructure.Unit.Tests`
- `test/Workflow.Engine.Extensions.Unit.Tests`

They use NUnit, Shouldly, NSubstitute and `System.IO.Abstractions.TestingHelpers`.

> Note: `Workflow.Engine.Extensions` references the **published** `Workflow.Engine` / `Workflow.Engine.Infrastructure` NuGet packages (1.1.0), not the in-repo projects. Restoring it requires access to nuget.org.

## Release process

The version to publish lives in `tag.version`. There are three GitHub Actions workflows:

- `nuget-publish.yml` runs when a pull request into `main` is closed. It builds and tests the solution, tags `v<tag.version>`, and publishes `Workflow.Engine` and `Workflow.Engine.Infrastructure` to nuget.org.
- `publish-nuget-on-demand.yml` is started manually. It republishes the core and infrastructure packages from a given tag with a given version.
- `publish-extensions-on-demand.yml` is started manually. It publishes `Workflow.Engine.Extensions` from a given tag with a given version.

The workflows need these secrets: `NUGET_API_KEY`, `REPO_ACCESS_USER` and `REPO_ACCESS_TOKEN`.
