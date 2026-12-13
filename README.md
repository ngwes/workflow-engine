# Workflow.Engine

A small .NET 10 library that **compiles C# workflow steps at runtime and runs them as a functional pipeline**.

You write each step (a *chapter*) as a plain C# class in a `.cs` file. You list the chapters to run, in order, in a JSON *plot* file. At runtime the engine:

1. loads the source files,
2. compiles them in memory with Roslyn,
3. instantiates the chapters,
4. runs the ones named in the plot, in plot order, passing the context returned by each chapter to the next.

Errors are values, not exceptions: every run returns `Either<Error, T>` (from [TinyFp](https://www.nuget.org/packages/tiny-fp)), and `Run` never throws.

This lets you change a workflow (add, remove or reorder steps, or edit their logic) by editing files, with no redeploy.

Upgrading from 1.x? See [Upgrading from 1.x](#upgrading-from-1x).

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
| Compilation fails | `Left`, code `error-compile-rules`. `Message` lists every compiler error, one per line, ordered by file path and then by position. Paths are compared ordinally, so `source10.cs` sorts before `source2.cs`. Each line starts with the source file path and the position, for example `chapters/A.cs(3,9): error CS0103: ...`. When no path is given, `source<N>.cs` is used instead (`N` is zero-based: `source0.cs`, `source1.cs`, …). An error without a source location does not start with a path. `Context` holds the same lines as a `string[]`. |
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
- `IntroductionsProvider` and `EpiloguesProvider` are called once per `Enrich` call (once per run with `ChaptersProviderEnricher`), not once per chapter. A provider may return an empty list. A `null` provider counts as an empty list, and `null` entries in the lists are ignored.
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

### Chapter contexts

Unloading has a limit: a reference held by your host code to a compiled type, or to an instance of one, keeps that run's load context alive.

The context that `Run` returns can be such a reference. To let a run's memory be freed, store only host or BCL types in the context. Objects, lambdas or event subscriptions whose types are defined in the compiled sources keep that run's assembly loaded for as long as the context is referenced.

## Upgrading from 1.x

2.0.0 has breaking changes. Each item below says what changed and what to do. A chapter that only implements `IChapter<T>` needs no change for the new interface.

### Requirements

- **The packages target .NET 10 only.** In 1.x they targeted .NET 8. *What to do:* run your host on .NET 10.
- **Chapter sources are compiled as C# 14.** In 1.x they were compiled as C# 12. *What to do:* nothing for most users. If a chapter that compiled in 1.x fails to compile, check the C# 13 and C# 14 breaking changes.

### Chapters and runs

- **The `pipeline-fp` package is gone.** `IChapter<T>` is now the library's own interface, with the same single method (`Forward(T context)`). `Workflow.Engine` no longer depends on `pipeline-fp`, and it is no longer one of the default compilation references. *What to do:* if a chapter uses `pipeline-fp` types, rewrite it without them. Also remove any `using PipelineFp...;` directive from chapter sources: it no longer compiles (CS0246), even when no `pipeline-fp` type is used. If your host used `pipeline-fp` types only because `Workflow.Engine` brought the package in, reference `pipeline-fp` from your own project.
- **Two chapters with the same name now fail the run when that name is in the plot.** In 1.x every chapter whose name was in the plot ran, even when several chapters had the same name. Now the run returns `Left` with `error-ambiguous-chapter`. Chapters that share a name that is not in the plot do no harm. *What to do:* give every chapter named in the plot a unique class name.
- **A chapter name repeated in the plot now runs at each position.** In 1.x a name that appeared more than once in the plot ran once. Now it runs once per position, using the same instance. *What to do:* if you repeated a name and relied on it running once, remove the duplicates from the plot.
- **Introductions and epilogues now forward the returned value.** In 1.x every step received the original context, and the values returned by introductions and by the chapter were dropped. Now each step receives the value returned by the previous one. *What to do:* nothing if your context is a class that you change in place. Check your introductions and epilogues if the context is a struct or immutable, or if they return a value other than the one they received.
- **`IntroductionsProvider` and `EpiloguesProvider` are called once per `Enrich` call, not once per chapter.** With `ChaptersProviderEnricher` that means once per run. All chapters are wrapped with the same delegates. *What to do:* if your provider relied on being called for each chapter (for example to create new delegates for each one), change it.
- **`Error.Context` follows a new rule.** In 1.x the runner replaced the `Context` of a chapter's error with the context the run started with, even when the chapter had set its own. Now a `Context` set by the chapter is kept. Otherwise it is the latest context (see [Error handling](#error-handling)). *What to do:* if you read `Context` from a failed run, expect the value the chapter set, or the latest context.

### Interfaces you call or implement

- **`IChaptersProvider<T>.Get` returns a `LoadedChapters<T>` that you must dispose.** It was `Task<Either<Error, IChapter<T>[]>>`. It is now `Task<Either<Error, LoadedChapters<T>>>`. `LoadedChapters<T>` holds the chapters in `Chapters`, and disposing it unloads the compiled assembly. `IRunner<T>` disposes it for you. *What to do:* if you call `Get`, read `.Chapters` and dispose the result (`using`). If you implement or wrap `IChaptersProvider<T>`, return a `LoadedChapters<T>`, and pass the one you wrapped as `owner`, so that disposing yours disposes it.
- **`ICompiler.Compile` takes types and returns a `CompiledAssembly`.** It was `Either<Error, Assembly> Compile(string[] source, MetadataReference[] externalMetadataReference)`. It is now `Either<Error, CompiledAssembly> Compile(string[] sources, Type[] externalTypes, string[]? sourcePaths = null)`. The compiler builds the references from `externalTypes`. `CompiledAssembly` is disposable, exposes the `Assembly`, and disposing it unloads the assembly. *What to do:* if you call or implement `ICompiler`, update the signature and dispose the result (see [Custom providers](#custom-providers)).
- **`Errors.NoErrorFound` is removed.** *What to do:* stop using it.
- **A compile error now lists every error.** In 1.x `Message` held the text of the first error only. Now `Message` has one line per error, each with the file path and position, and `Context` is a `string[]` with the same lines (see [Error handling](#error-handling)). *What to do:* if you parse the `Message` or the `Context` of `error-compile-rules`, update the code.
- **`ISourceCodeProvider.Get` must return one source per path, in the same order.** The paths now name the sources in compiler errors. A provider that returns more sources than there are paths, for example one that ignores the paths and returns a fixed set, now makes the run fail with `error-exception`. *What to do:* make your provider return one source for each path.
- **`ex.ToError()` is now public, and unwraps `TargetInvocationException`.** `ExceptionExtensions.ToError()` (namespace `Workflow.Engine.Extensions`, in the core package) was internal. For a `TargetInvocationException`, the error now carries the `Message` and `StackTrace` of the inner exception. In 1.x it used those of the wrapper. *What to do:* nothing for most users. You can now use it in custom providers to turn an exception into an `Error` with code `error-exception`.

### Dependency injection and file providers

- **The DI class is renamed** from `InitiliazationExtensions` to `InitializationExtensions`. The namespace (`Workflow.Engine.Extensions.Initialization`) is unchanged. *What to do:* nothing if you call the helpers as extension methods (`services.AddFileScopedWorkflowEngine<T>()`). If you name the class, use the new name.
- **The DI helpers no longer override earlier registrations.** In 1.x they always added their own. Now they use `TryAdd`: an `IFileSystem`, `ICompiler`, `IChaptersProvider<T>` or `IRunner<T>` registered before a helper is kept, and the file providers are added only if no `IPlotProvider` / `ISourceCodeProvider` is registered yet. `AddCustomPlotProvider` and `AddCustomSourceCodeProvider` replace any existing provider. *What to do:* nothing in most cases. If you registered one of these before calling a helper and relied on the helper replacing it, remove your registration (see [Dependency injection](#dependency-injection)).
- **The file providers return errors instead of throwing.** In 1.x, `FilePlotProvider` and `FileSourceCodeProvider` threw when called directly: for malformed JSON, for a directory path and for a read error. Through `Run`, nothing threw: a malformed plot, a directory as the plot path or a directory as a source path returned `Right(new T())` and no chapter ran. A missing file already gave `error-plot-file-not-found` or `error-source-code-file-not-found`, with an empty `Message`. Now all these cases return `Left`: `error-plot-file-invalid` for malformed JSON, `error-plot-file-not-found` or `error-source-code-file-not-found` for a missing file or a directory path, and `error-plot-file-unreadable` or `error-source-code-file-unreadable` for a read error. `Message` is `"<what>: <path>"`, `Context` is the path and, when an exception caused the error, `StackTrace` holds the exception (see [Error handling](#error-handling)). *What to do:* if you call a provider directly, handle the `Left` instead of catching exceptions. If you call `Run`, expect a `Left` where 1.x gave an empty success.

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

- `ci.yml` runs on every pull request into `main` and on every push to `main`. It restores, builds and tests the solution in Release.
- `release.yml` is started manually, with an existing tag as input. It checks out the tag, builds and tests the solution, and packs the three packages at the tag's version. It then creates the GitHub Release for the tag, with generated notes and marked as a prerelease when the tag has a suffix. Finally it publishes the packages to nuget.org with [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing), so no API key is stored. It fails if the tag is not `vMAJOR.MINOR.PATCH` (with an optional prerelease suffix), or if `Workflow.Engine` was not packed at the tag's version.

Changes reach `main` through pull requests. To release:

1. Create the tag on `main` and push it: `git fetch origin`, then `git tag vX.Y.Z origin/main` and `git push origin vX.Y.Z`.
2. Start the release: `gh workflow run release.yml -f tag=vX.Y.Z` (or **Run workflow** in the Actions tab).

If the publish fails, start `release.yml` again with the same tag. An existing GitHub Release is kept, and packages already on nuget.org are skipped. Only tags from `v2.0.0` on can be released this way: older tags don't contain MinVer, so their packages are not built at the tag's version and the run fails before publishing.

One-time setup:

- On nuget.org, a trusted publishing policy for repository owner `ngwes`, repository `workflow-engine` and workflow file `release.yml`, with no environment. For a private repository, a new policy stays active for 7 days only, until the first successful publish makes it permanent. You can restart the 7 days from nuget.org.
- A repository secret `NUGET_USER` with the nuget.org profile name (not the email) of the policy owner.

## Project status

This package was written some time ago as a hobby project, for fun, and is no longer actively maintained. If you need a fix or a feature, please open an issue: maintenance may resume on request.

## License

Apache-2.0. See [LICENSE](https://github.com/ngwes/workflow-engine/blob/main/LICENSE).
