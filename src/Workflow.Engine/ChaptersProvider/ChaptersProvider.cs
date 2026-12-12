using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TinyFp;
using TinyFp.Extensions;
using Workflow.Engine.Chapters;
using Workflow.Engine.Compilation;
using Workflow.Engine.Extensions;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;
using Workflow.Engine.SourceCodeProvider;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.ChaptersProvider;

public interface IChaptersProvider<T> where T : new()
{
    Task<Either<Error, LoadedChapters<T>>> Get(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths);
}

public class ChaptersProvider<T>(
    IPlotProvider plotProvider,
    ISourceCodeProvider sourceCodeProvider,
    ICompiler compiler
    ) : IChaptersProvider<T> where T : new()
{
    public Task<Either<Error, LoadedChapters<T>>> Get(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        params string[] sourceCodePaths)
        => SafeExecution.TryAsync(() => Load(
            plotPath,
            WithoutNulls(builtInChapters),
            externalTypes ?? [],
            sourceCodePaths ?? []));

    private Task<Either<Error, LoadedChapters<T>>> Load(
        string plotPath,
        IChapter<T>[] builtInChapters,
        Type[] externalTypes,
        string[] sourceCodePaths)
        => sourceCodeProvider.Get(sourceCodePaths)
        .BindAsync(sources => plotProvider.Get(plotPath)
        .BindAsync(plot => compiler.Compile(sources, externalTypes, sourceCodePaths)
                                   .Bind(compiledAssembly => SelectOrUnload(plot, compiledAssembly, builtInChapters))
                                   .AsTask()));

    // The compiled assembly is unloaded here unless a LoadedChapters takes ownership of it.
    private static Either<Error, LoadedChapters<T>> SelectOrUnload(
        Plot plot,
        CompiledAssembly compiledAssembly,
        IChapter<T>[] builtInChapters)
    {
        try
        {
            var selected = Select(plot, compiledAssembly, builtInChapters);

            if (selected.IsLeft)
            {
                compiledAssembly.Dispose();
            }

            return selected;
        }
        catch
        {
            compiledAssembly.Dispose();
            throw;
        }
    }

    private static Either<Error, LoadedChapters<T>> Select(
        Plot plot,
        CompiledAssembly compiledAssembly,
        IChapter<T>[] builtInChapters)
    {
        var names = plot.Chapters
                        .Where(name => name is not null)
                        .ToHashSet();

        var compiled = compiledAssembly.Assembly.ExportedTypes
                               .Where(type => typeof(IChapter<T>).IsAssignableFrom(type)
                                              && !type.IsAbstract
                                              && !type.IsInterface
                                              && !type.ContainsGenericParameters
                                              && names.Contains(type.Name))
                               .Select(type => new Candidate(type.Name, type.FullName, type, null));

        var builtIn = builtInChapters.Distinct<IChapter<T>>(ReferenceEqualityComparer.Instance)
                                     .Where(chapter => names.Contains(chapter.GetType().Name))
                                     .Select(chapter => new Candidate(chapter.GetType().Name, chapter.GetType().FullName, null, chapter));

        var groups = compiled.Concat(builtIn)
                             .GroupBy(candidate => candidate.Name)
                             .ToArray();

        var ambiguous = groups.FirstOrDefault(group => group.Count() > 1);

        if (ambiguous is not null)
        {
            return Either<Error, LoadedChapters<T>>.Left(
                AmbiguousChapterError.WithMessage($"{ambiguous.Key}: {string.Join(", ", ambiguous.Select(candidate => candidate.FullName))}"));
        }

        var chaptersByName = new Dictionary<string, IChapter<T>>();

        foreach (var group in groups)
        {
            var candidate = group.Single();

            if (candidate.BuiltIn is not null)
            {
                chaptersByName[group.Key] = candidate.BuiltIn;
                continue;
            }

            var instance = Instantiate(candidate.CompiledType);

            if (instance.IsLeft)
            {
                return Either<Error, LoadedChapters<T>>.Left(instance.UnwrapLeft());
            }

            chaptersByName[group.Key] = instance.Unwrap();
        }

        return Either<Error, LoadedChapters<T>>.Right(
            new LoadedChapters<T>([.. plot.Chapters
                                          .Where(name => name is not null && chaptersByName.ContainsKey(name))
                                          .Select(name => chaptersByName[name])],
                                  owner: compiledAssembly));
    }

    private static Either<Error, IChapter<T>> Instantiate(Type type)
    {
        try
        {
            return Either<Error, IChapter<T>>.Right((IChapter<T>)Activator.CreateInstance(type));
        }
        catch (Exception ex)
        {
            var reason = ex is TargetInvocationException { InnerException: not null } invocation
                ? invocation.InnerException
                : ex;

            return Either<Error, IChapter<T>>.Left(ChapterInstantiationError.WithMessage($"{type.FullName}: {reason.Message}"));
        }
    }

    private static TItem[] WithoutNulls<TItem>(TItem[] items) where TItem : class
        => items is null ? [] : [.. items.Where(item => item is not null)];

    private readonly record struct Candidate(string Name, string FullName, Type CompiledType, IChapter<T> BuiltIn);
}
