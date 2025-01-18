using System.Threading.Tasks;
using TinyFp;
using Workflow.Engine.Models;

namespace Workflow.Engine.PlotProviders;

public interface IPlotProvider
{
    public Task<Either<Error, Plot>> Get(params string[] segments);
}