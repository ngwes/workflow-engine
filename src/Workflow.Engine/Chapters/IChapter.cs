using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.Chapters;

public interface IChapter<T> where T : new()
{
    Task<Either<Error, T>> Forward(T context);
}
