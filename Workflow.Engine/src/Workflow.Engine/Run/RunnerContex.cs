using System;
using System.Reflection;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Run;

internal class RunnerContex<T> where T : new()
{
    internal string[] SourceCodePaths { get; set; } = [];
    internal string PlotPath { get; set; } = string.Empty;
    internal string[] SourceCodes { get; set; } = [];
    internal Plot Plot { get; set; }
    internal Assembly Assembly { get; set; }
    internal IChapter<T>[] CompiledChapters { get; set; } = [];
    internal IChapter<T>[] BuiltInChapters { get; set; } = [];
    internal Type[] ExternalTypes { get; set; } = [];
}