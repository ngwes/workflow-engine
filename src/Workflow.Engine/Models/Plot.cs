using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Workflow.Engine.Models;

[ExcludeFromCodeCoverage]
public class Plot
{
    public string[] Chapters { get; }

    private Plot()
    {
        Chapters = [];
    }

    private Plot(string[] chapters)
    {
        Chapters = chapters;
    }

    public static Plot WithChapters(string[] chapters)
        => new(chapters ?? []);

    public Plot WithChapter(string chapter)
        => new([.. Chapters.Append(chapter)]);
}