using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using PipelineFp.Pipelines;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TinyFp;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Constants;

public static class Compilation
{
    public const string NetStandardAssembly = "netstandard, Version=2.1.0.0, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51";
    public const string SystemCollectionsAssembly = "System.Collections, Version=4.1.2.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";
    public const string SystemRuntimeDll = "System.Runtime.dll";

    public static readonly CSharpParseOptions DefaultOptions
        = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);

    public static readonly string DotNetCoreDirectory
        = Path.GetDirectoryName(typeof(object).Assembly.Location);

    public static readonly string DotNetStandard
        = Assembly.Load(NetStandardAssembly).Location;

    public static readonly string SystemCollections
        = Assembly.Load(SystemCollectionsAssembly).Location;

    public static readonly List<MetadataReference> References
        = [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Dictionary<,>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IEnumerable<>).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.GetExecutingAssembly().Location),
            MetadataReference.CreateFromFile(Assembly.GetCallingAssembly().Location),
            MetadataReference.CreateFromFile(Path.Combine(DotNetCoreDirectory, SystemRuntimeDll)),
            MetadataReference.CreateFromFile(Path.Combine(DotNetCoreDirectory, DotNetStandard)),
            MetadataReference.CreateFromFile(Path.Combine(DotNetCoreDirectory, SystemCollections)),
            MetadataReference.CreateFromFile(typeof(System.Text.Json.JsonSerializer).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Unit).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Pipeline<ExecutionContext>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IChapter).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Linq.Expressions.BlockExpression).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Console).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.ComponentModel.TypeConverter).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Collections.Specialized.INotifyCollectionChanged).Assembly.Location),
        ];
}