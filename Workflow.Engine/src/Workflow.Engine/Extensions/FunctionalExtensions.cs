using System;

namespace Workflow.Engine.Extensions;

internal static class FunctionalExtensions
{
    internal static T Using<T, V>(V disposable, Func<V, T> action) where V : IDisposable
    {
        using (disposable)
        {
            return action(disposable);
        }
    }
}