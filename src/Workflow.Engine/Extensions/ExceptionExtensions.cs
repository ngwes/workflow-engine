using System;
using System.Reflection;
using Workflow.Engine.Models;
using static Workflow.Engine.Constants.Errors;

namespace Workflow.Engine.Extensions;

public static class ExceptionExtensions
{
    public static Error ToError(this Exception ex)
    {
        var reason = ex is TargetInvocationException { InnerException: not null } invocation
            ? invocation.InnerException
            : ex;

        return GenericExceptionError
            .WithMessage(reason.Message)
            .WithStackTrace(reason.StackTrace);
    }
}
