using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.SourceCodeProvider;

public interface ISourceCodeProvider
{
    public Task<Either<Error, string[]>> Get(params string[] sourceCodesPaths);
}
