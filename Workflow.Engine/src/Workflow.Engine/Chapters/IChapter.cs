using PipelineFp.Steps;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

public interface IChapter<T> : IAsyncStep<Error, T>;
internal interface IExceptionChapter<T> : IOnExceptionAsyncStep<Error, T>;
internal interface IErrorChapter<T> : IOnErrorAsyncStep<Error, T>;
