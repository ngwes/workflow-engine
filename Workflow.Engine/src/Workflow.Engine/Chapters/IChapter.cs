using PipelineFp.Steps;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

public interface IChapter<T> : IAsyncStep<Error, T> where T : new();
internal interface IExceptionChapter<T> : IOnExceptionAsyncStep<Error, T> where T : new();
internal interface IErrorChapter<T> : IOnErrorAsyncStep<Error, T> where T : new();
