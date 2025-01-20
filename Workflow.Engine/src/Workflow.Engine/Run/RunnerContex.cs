using System.Reflection;
using Workflow.Engine.Chapters;
using Workflow.Engine.Models;

namespace Workflow.Engine.Run;

internal class RunnerContex
{
    public string[] SourceCodePaths { get; set; }
    public string PlotPath { get; set; }
    public string[] SourceCodes { get; set; }
    public Plot Plot { get; set; }
    public Assembly Assembly { get; set; }
    public IChapter[] Steps { get; set; }
    public IChapter[] BuiltInChapters { get; set; }
}