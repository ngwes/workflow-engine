using System;
using System.Reflection;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Run;

internal class RunnerContex<T>
{
    public string[] SourceCodePaths { get; set; } = [];
    public string PlotPath { get; set; } = string.Empty;
    public string[] SourceCodes { get; set; } = [];
    public Plot Plot { get; set; }
    public Assembly Assembly { get; set; }
    public IChapter<T>[] CompiledChapters { get; set; } = [];
    public IChapter<T>[] BuiltInChapters { get; set; } = [];
    public Type[] ExternalTypes { get; set; } = [];
}