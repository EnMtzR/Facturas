using Microsoft.Extensions.Configuration;

namespace Facturas.Web.Tests.Arranque;

internal static class TestConfiguration
{
    public static IConfiguration Build(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => (string?)setting.Value))
            .Build();
}
