using PipelineFp.Steps;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

public interface IChapter : IAsyncStep<Error, ExecutionContext>
{
}
