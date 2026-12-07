using Facturas.Domain.Timbrado;
using Facturas.Web.Timbrado;

namespace Facturas.Web.Tests.Timbrado;

public class SimulatedStampProviderTests
{
    [Fact]
    public async Task Stamp_returns_a_stamped_result_with_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();
        var request = new StampRequest(
            "ABC120101AB1",
            "XAXX010101000",
            "Comercializadora del Valle, S.A. de C.V.",
            "G03",
            100m,
            16m,
            116m,
            [new StampRequestLine("01010101", "H87", "Martillo", 1m, 100m, 0.16m)]);

        var result = await provider.StampAsync(request);

        Assert.Equal(StampStatus.Stamped, result.Status);
        Assert.True(Guid.TryParse(result.Uuid, out _));
        Assert.False(string.IsNullOrWhiteSpace(result.Folio));
    }

    [Fact]
    public async Task Each_stamp_returns_a_different_uuid_and_folio()
    {
        var provider = new SimulatedStampProvider();
        var request = new StampRequest(
            "ABC120101AB1",
            "XAXX010101000",
            "Comercializadora del Valle, S.A. de C.V.",
            "G03",
            100m,
            16m,
            116m,
            []);

        var first = await provider.StampAsync(request);
        var second = await provider.StampAsync(request);

        Assert.NotEqual(first.Uuid, second.Uuid);
        Assert.NotEqual(first.Folio, second.Folio);
    }
}
