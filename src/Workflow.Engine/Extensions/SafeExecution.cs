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

    // Runs one step of a chain over its input. A failure (Left or exception) that does not already
    // carry a Context gets the step's input attached, so the error reports the latest context.
    internal static async Task<Either<Error, T>> Step<T>(Func<T, Task<Either<Error, T>>> step, T input)
    {
        try
        {
            var result = await step(input);

            if (result.IsLeft)
            {
                var error = result.UnwrapLeft();

                if (error.Context is null)
                {
                    return Either<Error, T>.Left(error.WithContext(input));
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            return Either<Error, T>.Left(ex.ToError().WithContext(input));
        }
    }
}
