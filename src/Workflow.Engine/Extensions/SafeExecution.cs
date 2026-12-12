using System;
using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.Extensions;

internal static class SafeExecution
{
    internal static async Task<Either<Error, R>> TryAsync<R>(Func<Task<Either<Error, R>>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            return Either<Error, R>.Left(ex.ToError());
        }
    }
}
