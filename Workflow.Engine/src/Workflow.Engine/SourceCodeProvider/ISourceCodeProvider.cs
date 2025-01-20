using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.SourceCodeProvider;

public interface ISourceCodeProvider
{
    Task<Either<Error, Plot>> Get(params string[] segments);
}
