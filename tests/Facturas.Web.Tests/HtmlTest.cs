using System.Net;
using System.Text.RegularExpressions;

namespace Facturas.Web.Tests;

internal static class HtmlTest
{
    public static async Task<string> ReadHtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    public static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"La página {path} debe incluir el token antiforgery.");
        return match.Groups[1].Value;
    }
}
