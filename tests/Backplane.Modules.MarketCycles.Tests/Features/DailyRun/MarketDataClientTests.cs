using System.Net;
using Backplane.Modules.MarketCycles.Features.DailyRun;
using Backplane.Modules.MarketCycles.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backplane.Modules.MarketCycles.Tests.Features.DailyRun;

public sealed class MarketDataClientTests
{
    private const string Chart = """
        {"chart":{"result":[{"meta":{"gmtoffset":-18000},"timestamp":[1763562600,1763649000,1763735400],
        "indicators":{"quote":[{}],"adjclose":[{"adjclose":[10.5,null,11.25]}]}}]}}
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetSeriesAsync_SkipsMissingValuesAndSendsTheKey()
    {
        Uri? requested = null;
        var client = CreateFred(request =>
        {
            requested = request.RequestUri;
            return StubHandler.Text("""{"observations":[{"date":"2026-08-01","value":"4.2"},{"date":"2026-09-01","value":"."},{"date":"2026-10-01","value":"4.4"}]}""");
        });

        var series = await client.GetSeriesAsync("UNRATE", new DateOnly(2022, 11, 20), new DateOnly(2026, 11, 20), Cancellation);

        Assert.Equal([new DatedValue(new DateOnly(2026, 8, 1), 4.2), new DatedValue(new DateOnly(2026, 10, 1), 4.4)], series.Observations);
        Assert.Contains("series_id=UNRATE&observation_start=2022-11-20&observation_end=2026-11-20", requested!.Query, StringComparison.Ordinal);
        Assert.Contains("api_key=test-key", requested.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetSeriesAsync_WhenTheKeyIsRejected_FailsWithoutShowingIt()
    {
        var client = CreateFred(_ => StubHandler.Text("{}", HttpStatusCode.BadRequest));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetSeriesAsync("UNRATE", default, default, Cancellation));

        Assert.Contains("FredApiKey", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("test-key", ex.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetClosesAsync_ReadsAdjustedClosesInExchangeTimeAndLeavesOutUnknownTickers()
    {
        var client = CreateYahoo(request => request.RequestUri!.AbsolutePath.EndsWith("/SPY", StringComparison.Ordinal)
            ? StubHandler.Text(Chart)
            : StubHandler.Text("{}", HttpStatusCode.NotFound));

        var closes = await client.GetClosesAsync(["SPY", "GONE"], Cancellation);

        Assert.Equal(["SPY"], closes.Keys);
        Assert.Equal([new DatedValue(new DateOnly(2025, 11, 19), 10.5), new DatedValue(new DateOnly(2025, 11, 21), 11.25)], closes["SPY"].Observations);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task GetClosesAsync_ToleratesAFewFailedTickersButNotMany(int failing, bool fails)
    {
        var tickers = Enumerable.Range(0, 20).Select(i => $"T{i:00}").ToList();
        var client = CreateYahoo(request => tickers.Take(failing).Any(t => request.RequestUri!.AbsolutePath.EndsWith(t, StringComparison.Ordinal))
            ? StubHandler.Text("", HttpStatusCode.InternalServerError)
            : StubHandler.Text(Chart));

        var error = await Record.ExceptionAsync(() => client.GetClosesAsync(tickers, Cancellation));

        Assert.Equal(fails, error is HttpRequestException);
    }

    [Fact]
    public async Task GetFundamentalsAsync_SendsTheSessionAndReadsRawFigures()
    {
        var client = CreateYahoo(request => request.RequestUri switch
        {
            { Host: "fc.yahoo.com" } => WithCookie(StubHandler.Text("", HttpStatusCode.NotFound)),
            { AbsolutePath: "/v1/test/getcrumb" } => StubHandler.Text("cr/umb"),
            var uri when uri!.Query.Contains("crumb=cr%2Fumb", StringComparison.Ordinal) && request.Headers.GetValues("Cookie").Single() == "A3=abc" => StubHandler.Text("""
                {"quoteSummary":{"result":[{"price":{"shortName":"Demo Corp"},"assetProfile":{"sector":"Technology"},
                "summaryDetail":{"marketCap":{"raw":5000000000,"fmt":"5B"},"forwardPE":{}},
                "financialData":{"returnOnEquity":{"raw":0.21},"debtToEquity":{}},"defaultKeyStatistics":{"forwardPE":{"raw":14.5}}}]}}
                """),
            _ => StubHandler.Text("", HttpStatusCode.Unauthorized),
        });

        var fundamentals = await client.GetFundamentalsAsync(["DEMO"], Cancellation);

        Assert.Equal(
            new Fundamentals { Name = "Demo Corp", Sector = "Technology", MarketCap = 5e9, ReturnOnEquity = 0.21, ForwardPe = 14.5 },
            fundamentals["DEMO"]);
    }

    [Fact]
    public void Parse_WithMembersTable_ReadsTickersNamesAndSectors()
    {
        const string Html = """
            <table class="infobox"><tr><th>Founded</th></tr></table>
            <table id="constituents"><tbody><tr><th><a href="/x">Symbol</a></th><th>Security</th><th><a href="/y">GICS</a> Sector</th></tr>
            <tr id="a"><td><a data-mw='{"a":1}' href="/z">BRK.B</a></td><td>Berkshire Hathaway</td><td>Financials</td></tr>
            <tr><td>T</td><td>AT&amp;T</td><td>Communication Services
            </td></tr></tbody></table>
            """;

        var members = IndexMembersClient.Parse(Html);

        Assert.Equal([new IndexMember("BRK-B", "Berkshire Hathaway", "Financials"), new IndexMember("T", "AT&T", "Communication Services")], members);
    }

    [Fact]
    public async Task GetMembersAsync_WhenThePageChanged_FailsInsteadOfScreeningNothing()
    {
        using var http = new HttpClient(new StubHandler(_ => StubHandler.Text("<html></html>"))) { BaseAddress = IndexMembersClient.BaseAddress };

        await Assert.ThrowsAsync<InvalidDataException>(() => new IndexMembersClient(http).GetMembersAsync("sp500", Cancellation));
    }

    private static HttpResponseMessage WithCookie(HttpResponseMessage response)
    {
        response.Headers.Add("Set-Cookie", "A3=abc; Domain=.yahoo.com; Secure");
        return response;
    }

    private static FredClient CreateFred(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new HttpClient(new StubHandler(respond)) { BaseAddress = FredClient.BaseAddress }, Options.Create(new MarketCyclesOptions { FredApiKey = "test-key" }));

    private static YahooClient CreateYahoo(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new HttpClient(new StubHandler(respond)) { BaseAddress = YahooClient.BaseAddress }, NullLogger<YahooClient>.Instance);
}
