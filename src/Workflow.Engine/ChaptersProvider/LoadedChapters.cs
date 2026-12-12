#nullable enable
using System;
using System.Threading;
using Workflow.Engine.Chapters;

namespace Workflow.Engine.ChaptersProvider;

public sealed class LoadedChapters<T> : IDisposable where T : new()
{
    private IDisposable? _owner;

    public LoadedChapters(IChapter<T>[] chapters, IDisposable? owner = null)
    {
        Chapters = chapters;
        _owner = owner;
    }

    public IChapter<T>[] Chapters { get; }

    public void Dispose()
    {
        try
        {
            Interlocked.Exchange(ref _owner, null)?.Dispose();
        }
        catch
        {
            // A dispose failure never replaces the run result.
        }
    }
}
