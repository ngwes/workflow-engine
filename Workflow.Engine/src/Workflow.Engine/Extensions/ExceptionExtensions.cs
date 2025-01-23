using System;
using Workflow.Engine.Models;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Extensions;

internal static class ExceptionExtensions
{
    internal static Error ToError(this Exception ex)
        => GenericExceptionError
        .WithMessage(ex.Message)
        .WithStackTrace(ex.StackTrace);
}