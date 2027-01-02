using System.Net;
using System.Text.RegularExpressions;

namespace Backplane.Modules.MarketCycles.Features.DailyRun;

/// <summary>Reads the members of the S&amp;P indexes from Wikipedia's lists.</summary>
internal sealed partial class IndexMembersClient(HttpClient http)
{
    public static Uri BaseAddress { get; } = new("https://en.wikipedia.org/");

    /// <summary>Every list has hundreds of companies. Fewer means the page changed and wasn't read properly.</summary>
    private const int MinMembers = 300;

    public async Task<IReadOnlyList<IndexMember>> GetMembersAsync(string index, CancellationToken cancellationToken)
    {
        var size = index switch
        {
            "sp500" => "500",
            "sp400" => "400",
            "sp600" => "600",
            _ => throw new ArgumentException($"'{index}' isn't a known index.", nameof(index)),
        };
        var html = await http.GetStringAsync(new Uri($"wiki/List_of_S%26P_{size}_companies", UriKind.Relative), cancellationToken);
        var members = Parse(html);
        return members.Count >= MinMembers
            ? members
            : throw new InvalidDataException($"Found only {members.Count} companies in Wikipedia's list for {index}. The page may have changed.");
    }

    /// <summary>Reads the first table that has a symbol and a sector column.</summary>
    internal static IReadOnlyList<IndexMember> Parse(string html)
    {
        foreach (var table in Table().Matches(html).Select(m => m.Value))
        {
            var rows = Row().Matches(table).Select(r => Cell().Matches(r.Value).Select(c => ToText(c.Groups["content"].Value)).ToList()).ToList();
            var header = rows.Count > 0 ? rows[0] : [];
            var symbol = header.IndexOf("Symbol");
            var sector = header.FindIndex(h => h.Contains("Sector", StringComparison.Ordinal));
            var name = header.FindIndex(h => h is "Security" or "Company");
            if (symbol < 0 || sector < 0)
            {
                continue;
            }

            return [.. rows.Skip(1)
                .Where(r => r.Count > Math.Max(symbol, Math.Max(sector, name)) && r[symbol].Length > 0)
                .Select(r => new IndexMember(r[symbol].Replace('.', '-'), name < 0 ? null : r[name], r[sector]))]; // Yahoo writes BRK.B as BRK-B.
        }

        return [];
    }

    private static string ToText(string html) => WebUtility.HtmlDecode(Tag().Replace(html, "")).Trim();

    [GeneratedRegex("<table.*?</table>", RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 5000)]
    private static partial Regex Table();

    [GeneratedRegex("<tr.*?</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 5000)]
    private static partial Regex Row();

    [GeneratedRegex("<t[hd](?:\\s[^>]*)?>(?<content>.*?)</t[hd]>", RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 5000)]
    private static partial Regex Cell();

    [GeneratedRegex("<[^>]+>", RegexOptions.None, matchTimeoutMilliseconds: 5000)]
    private static partial Regex Tag();
}
