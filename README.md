# Workflow.Engine

A small .NET 10 library that **compiles C# workflow steps at runtime and runs them as a functional pipeline**.

You write each step (a *chapter*) as a plain C# class in a `.cs` file. You list the chapters to run, in order, in a JSON *plot* file. At runtime the engine:

1. loads the source files,
2. compiles them in memory with Roslyn,
3. instantiates the chapters,
4. runs the ones named in the plot, in plot order, passing the context returned by each chapter to the next.

Errors are values, not exceptions: every run returns `Either<Error, T>` (from [TinyFp](https://www.nuget.org/packages/tiny-fp)), and `Run` never throws.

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

All packages target `net10.0`.

## Concepts

| Term | Meaning |
|---|---|
| **Context** (`T`) | A user-defined class or struct with a public parameterless constructor (`where T : new()`). The runner creates one with `new T()` per run, passes it to the first chapter, and passes each chapter's returned value to the next. |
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
- It is parsed as **C# 14**.
- It can reference only the default assemblies (see [Compilation references](#compilation-references)) plus the assemblies of the types you pass as `externalTypes`.

### 3. Write the plot (`plot.json`)

```json
[
  "ValidateOrder",
  "ChargePayment"
]
```

### 4. Register and run

`ServiceCollection` and `BuildServiceProvider` come from the `Microsoft.Extensions.DependencyInjection` package (the Generic Host already includes it). The samples assume implicit usings (`System`, `System.Collections.Generic`, ...).

```csharp
using Microsoft.Extensions.DependencyInjection;
using Workflow.Engine.Extensions.Initialization;
using Workflow.Engine.Run;
using MyApp;

var services = new ServiceCollection();
services.AddFileScopedWorkflowEngine<OrderContext>();

var provider = services.BuildServiceProvider();
var runner = provider.GetRequiredService<IRunner<OrderContext>>();

var result = await runner.Run(
    "plot.json",
    [new ChargePayment()],          // built-in chapters: your own IChapter<OrderContext> classes (optional overload)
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
     3. ICompiler.Compile(sources, externalTypes, paths)
                                         → CompiledAssembly (own collectible load context)
     4. exported IChapter<T> types named in the plot → instances
        ∪ built-in chapters named in the plot
        → one entry per plot position         → LoadedChapters<T>
 └─ context = new T()
    for each chapter: context = await chapter.Forward(context)   (stops at the first Left)
 └─ LoadedChapters<T>.Dispose()           → unloads the compiled assembly
```

`IChaptersProvider<T>.Get` returns a disposable `LoadedChapters<T>`. Disposing it unloads the assembly compiled for that call. The runner disposes it at the end of every run. If you call `Get` yourself, dispose the result. If selecting the chapters fails, `Get` unloads the compiled assembly before returning `Left`. An exception thrown while unloading never replaces the result of a run.

Selection rules:

- Chapters are matched against the plot by `GetType().Name`.
- Each plot entry runs at its position. A name that appears more than once in the plot runs once per position, using the same instance.
- A name in the plot that matches no compiled or built-in chapter is **silently skipped**.
- Only the compiled chapters named in the plot are instantiated. Compiled or built-in chapters that are not named in the plot never run.
- If two or more chapters (compiled or built-in) share a name that is in the plot, the run fails with `error-ambiguous-chapter`. The same built-in instance passed twice counts once.
- Compiled and built-in chapters mix freely. Only the plot order counts.
- `null` built-in chapters and `null` plot entries are ignored.

## Error handling

| Situation | Result |
|---|---|
| Plot file missing (or the path is empty, `null` or a directory) | `Left`, code `error-plot-file-not-found` |
| Plot file is not a JSON array of strings (e.g. a trailing comma, `null` or an object) | `Left`, code `error-plot-file-invalid` |
| Plot file cannot be read (I/O error or access denied) | `Left`, code `error-plot-file-unreadable` |
| Source file missing (or the path is empty, `null` or a directory) | `Left`, code `error-source-code-file-not-found` |
| Source file cannot be read (I/O error or access denied) | `Left`, code `error-source-code-file-unreadable` |
| `externalTypes` contains `null`, or a type whose assembly cannot be referenced (dynamic, or with neither a file location nor in-memory metadata) | `Left`, code `error-invalid-reference`. For a type whose assembly cannot be referenced, `Message` names the type. |
| Compilation fails | `Left`, code `error-compile-rules`. `Message` lists every compiler error, one per line, ordered by file path and then by position. Paths are compared ordinally, so `source10.cs` sorts before `source2.cs`. Each line starts with the source file path, or with `source<N>.cs` when no path is given (`N` is zero-based: `source0.cs`, `source1.cs`, …). An error without a source location does not start with a path. `Context` holds the same lines as a `string[]`. |
| Two or more chapters share a name in the plot | `Left`, code `error-ambiguous-chapter`. `Message` lists their full type names. |
| A compiled chapter cannot be instantiated (e.g. its constructor throws) | `Left`, code `error-chapter-instantiation`. `Message` holds the type name and the reason. |
| A chapter returns `Left(error)` | `Left(error)`. If the chapter did not set `Context`, it is set to the context the chapter received. |
| A chapter throws | `Left`, code `error-exception`, with the exception's `Message` and `StackTrace`, and `Context` set to the context the chapter received |
| Any other exception (e.g. in a provider or in the context constructor) | `Left`, code `error-exception`, with the exception's `Message` and `StackTrace`. If it comes from a file provider, `Context` is the file path. |

The not-found, invalid and unreadable errors of the file providers (`FilePlotProvider`, `FileSourceCodeProvider`) name the file: `Message` is `"<what>: <path>"` (for example `Plot file is invalid: plot.json`) and `Context` is the path. When an exception caused an invalid or unreadable error, `StackTrace` holds that exception (type, message and stack trace), so you can see the JSON line and position or the I/O reason. Any other exception from a file provider keeps the exception's own `Message`, with `Context` set to the path.

"Access denied" gives `*-unreadable` only when the file exists but cannot be opened. If the process cannot access the file's folder, .NET reports the file as missing, and the error is `*-not-found`.

The errors are exposed as static `Error` values in `Workflow.Engine.Constants.Errors`. Compare codes like this: `error.Code == Errors.AmbiguousChapterError.Code`.

> The `Context` attached to a chapter error is the latest context: the value returned by the last chapter that succeeded (or the new `T()` if the first chapter fails). With enrichment, it is the value the failing introduction, chapter or epilogue received (see [Introductions and epilogues](#introductions-and-epilogues-enrichment)). This holds for structs and immutable contexts too.

## Introductions and epilogues (enrichment)

You can wrap **every** chapter with cross-cutting steps, such as logging, auditing or guards. There are two kinds:

- *Introductions* run before each chapter.
- *Epilogues* run after each chapter.

```csharp
using Workflow.Engine.ChaptersProvider;
using Workflow.Engine.Compilation;
using Workflow.Engine.Enrichment;
using Workflow.Engine.Run;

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
- Each step receives the value returned by the previous step (introduction → chapter → epilogue), so structs and immutable contexts work.
- An error raised inside the chain gets the latest context, as described in [Error handling](#error-handling): the value the failing step received, unless the step set its own `Context`. An exception becomes `error-exception`.
- `IntroductionsProvider` and `EpiloguesProvider` are called once per `Enrich` call (once per run with `ChaptersProviderEnricher`), not once per chapter. A `null` provider counts as an empty list, and `null` entries in the lists are ignored.
- If enrichment fails, the run returns `Left` and the loaded chapters are disposed.
- The DI helpers do not register enrichment, so you wire it yourself as shown above.

## Dependency injection

`Workflow.Engine.Extensions` is an optional package: install it only if you use `Microsoft.Extensions.DependencyInjection`.

Namespace: `Workflow.Engine.Extensions.Initialization` (class `InitializationExtensions`). Every registration is a **singleton**.

The helpers do not override what is already registered: `ICompiler`, `IFileSystem`, `IChaptersProvider<T>` and `IRunner<T>` are added only if they are not registered yet, and the file providers only if no `IPlotProvider` / `ISourceCodeProvider` is registered yet. So you can register your own `IFileSystem` (or compiler) first, and you can register several context types. `AddCustomPlotProvider` and `AddCustomSourceCodeProvider` replace any existing `IPlotProvider` / `ISourceCodeProvider` registration, so your providers win whatever the order of the calls.

`IPlotProvider` and `ISourceCodeProvider` are shared by every context type. Calling `AddCustomScopedWorkflowEngine` for a second context replaces the providers registered for the first one.

The check is on the closed types (for example `IRunner<OrderContext>`). An open-generic registration such as `services.AddSingleton(typeof(IRunner<>), typeof(MyRunner<>))` does not stop the helpers from adding their own `Runner<T>`, and the helper's registration is the one resolved.

| Method | Registers |
|---|---|
| `AddWorkflowEngine<T>()` | `ICompiler`, `IFileSystem` (real file system), `IChaptersProvider<T>` and `IRunner<T>`. You must register an `IPlotProvider` and an `ISourceCodeProvider` yourself. |
| `AddFileScopedWorkflowEngine<T>()` | The engine, plus `FilePlotProvider` and `FileSourceCodeProvider` |
| `AddCustomScopedWorkflowEngine<T>(plotProvider, sourceCodeProvider)` | The engine, plus your provider instances |
| `AddFilePlotProvider()` / `AddFileSourceCodeProvider()` | The file-based providers only. They need an `IFileSystem`, which `AddWorkflowEngine<T>()` registers. |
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

`ISourceCodeProvider.Get` must return one source per path, in the same order: the paths label the compiler errors. Returning more sources than paths makes the run fail with `error-exception`.

Providers should return `Left` instead of throwing. To turn an exception into an `Error` with code `error-exception`, use the public extension `ex.ToError()`. It ships in the core `Workflow.Engine` package, in namespace `Workflow.Engine.Extensions`: you don't need the optional `Workflow.Engine.Extensions` package for it.

Build plots with `Plot.WithChapters(string[])` or `plot.WithChapter(string)`.

You can also replace the compiler:

```csharp
public interface ICompiler
{
    Either<Error, CompiledAssembly> Compile(string[] sources, Type[] externalTypes, string[]? sourcePaths = null);
}
```

Return `new CompiledAssembly(assembly, loadContext)`. Disposing it unloads `loadContext` once, if it is collectible.

## Compilation references

Compiled chapters can use these assemblies out of the box:

- the BCL core (`System.Runtime`, `netstandard`, `System.Collections`, LINQ, `System.Linq.Expressions`, `System.ComponentModel.TypeConverter`, `System.ObjectModel`)
- `System.Console`
- `System.Text.Json`
- TinyFp and `Workflow.Engine`

Every other assembly must be brought in by passing one of its types in `externalTypes`.

Every call to `Run` compiles the sources again into a uniquely named assembly. That assembly is loaded into its own collectible `AssemblyLoadContext`, which is unloaded when the run ends. Its memory is reclaimed once nothing references the compiled types any more. Parallel runs each get their own load context.

At run time, the compiled chapters bind to exactly the assemblies they were compiled against: the default references listed above and the assemblies of the types you pass in `externalTypes`. Anything else they need is resolved through the load contexts of those assemblies. This also works when `Workflow.Engine` itself lives in a custom `AssemblyLoadContext`, as in plugin hosts.

Single-file published apps (`PublishSingleFile`) are supported: when an assembly has no file location, its reference is built from its in-memory metadata.

## Building and testing

```bash
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

The repository contains these test projects:

- `test/Workflow.Engine.Unit.Tests`: the compiler (metadata references, load context, compiled assembly) and the enricher
- `test/Workflow.Engine.Integration.Tests`: the runner and the chapters provider, end-to-end over a `MockFileSystem`
- `test/Workflow.Engine.Infrastructure.Unit.Tests`
- `test/Workflow.Engine.Extensions.Unit.Tests`

They use NUnit, Shouldly, NSubstitute and `System.IO.Abstractions.TestingHelpers`.

## Release process

Versions come from git tags, through [MinVer](https://github.com/adamralph/minver). There is no version file: a commit tagged `vX.Y.Z` builds as `X.Y.Z`. An untagged commit builds as a prerelease based on the nearest tag in its history. After a release tag, the version is one patch above it, for example `1.2.2-alpha.0.6` after `v1.2.1`. After a prerelease tag, the tag's version is kept, with the height appended (for example `2.0.0-rc.1.3`). The height is the number of commits since the tag. Where the history has merges, MinVer counts the commits along the first path it follows, first parents first, which is not always the shortest one.

There are two GitHub Actions workflows:

- `ci.yml` runs on every pull request into `development` or `main`, and on every push to `development`. It restores, builds and tests the solution in Release.
- `release.yml` is started manually, with an existing tag as input. It checks out the tag, builds and tests the solution, and packs the three packages at the tag's version. It then creates the GitHub Release for the tag, with generated notes and marked as a prerelease when the tag has a suffix. Finally it publishes the packages to nuget.org with [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing), so no API key is stored. It fails if the tag is not `vMAJOR.MINOR.PATCH` (with an optional prerelease suffix), or if `Workflow.Engine` was not packed at the tag's version.

To release:

1. Merge `development` into `main`.
2. Create the tag on `main` and push it: `git fetch origin`, then `git tag vX.Y.Z origin/main` and `git push origin vX.Y.Z`.
3. Start the release: `gh workflow run release.yml -f tag=vX.Y.Z` (or **Run workflow** in the Actions tab).
4. Merge `main` back into `development`, so that later builds of `development` are versioned after `vX.Y.Z`.

If the publish fails, start `release.yml` again with the same tag. An existing GitHub Release is kept, and packages already on nuget.org are skipped. Only tags from `v2.0.0` on can be released this way: older tags don't contain MinVer, so their packages are not built at the tag's version and the run fails before publishing.

One-time setup:

- On nuget.org, a trusted publishing policy for repository owner `ngwes`, repository `workflow-engine` and workflow file `release.yml`, with no environment. For a private repository, a new policy stays active for 7 days only, until the first successful publish makes it permanent. You can restart the 7 days from nuget.org.
- A repository secret `NUGET_USER` with the nuget.org profile name (not the email) of the policy owner.

## License

Apache-2.0. See [LICENSE](https://github.com/ngwes/workflow-engine/blob/main/LICENSE).
