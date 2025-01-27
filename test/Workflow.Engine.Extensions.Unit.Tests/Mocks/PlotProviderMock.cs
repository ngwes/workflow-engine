using NSubstitute;
using TinyFp;
using Workflow.Engine.Models;
using Workflow.Engine.PlotProviders;

namespace Workflow.Engine.Extensions.Unit.Tests.Mocks;

internal class PlotProviderMock : IPlotProvider
{
    public static readonly IPlotProvider PlotProvider = Substitute.For<IPlotProvider>();

    public Task<Either<Error, Plot>> Get(string plotPath)
        => PlotProvider.Get(plotPath);
}