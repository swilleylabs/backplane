using System.ComponentModel.DataAnnotations;

namespace Backplane.Modules.MarketCycles;

/// <summary>The <c>Modules:MarketCycles</c> configuration section.</summary>
internal sealed record MarketCyclesOptions : IValidatableObject
{
    public const string Section = "Modules:MarketCycles";

    public static IReadOnlyList<string> KnownIndexes { get; } = ["sp500", "sp400", "sp600"];

    /// <summary>Off by default, because the module needs a database and a FRED key.</summary>
    public bool Enabled { get; init; }

    /// <summary>The name of the MySQL connection string, under <c>ConnectionStrings</c>.</summary>
    [Required]
    public string Connection { get; init; } = "backplane";

    /// <summary>A free key from fred.stlouisfed.org. A secret: environment variable or user-secrets only.</summary>
    public string? FredApiKey { get; init; }

    /// <summary>When the run happens on weekdays, in <see cref="TimeZone"/>. The default is after the US market closes.</summary>
    public TimeOnly RunAt { get; init; } = new(17, 37);

    public string TimeZone { get; init; } = "America/New_York";

    /// <summary>How much the macro data counts. The market's own rotation gets the rest.</summary>
    [Range(0, 1)]
    public double MacroWeight { get; init; } = 0.6;

    /// <summary>Whether to look for strong companies with a beaten-down price. Without it, a run only reads the cycle.</summary>
    public bool ScreenStocks { get; init; } = true;

    /// <summary>The indexes to screen: <c>sp500</c>, <c>sp400</c>, <c>sp600</c>. The default is <c>sp500</c>.</summary>
    public IReadOnlyList<string> Indexes { get; init; } = [];

    /// <summary>Tickers to screen instead of an index.</summary>
    public IReadOnlyList<string> Tickers { get; init; } = [];

    /// <summary>How far below its 52-week high a stock must be, as a fraction.</summary>
    [Range(0.01, 0.95)]
    public double MinDrawdown { get; init; } = 0.20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Enabled && string.IsNullOrWhiteSpace(FredApiKey))
        {
            yield return new ValidationResult("FredApiKey is required. Get a free key at https://fred.stlouisfed.org/docs/api/api_key.html.", [nameof(FredApiKey)]);
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out _))
        {
            yield return new ValidationResult($"'{TimeZone}' isn't a known time zone.", [nameof(TimeZone)]);
        }

        foreach (var index in Indexes.Where(i => !KnownIndexes.Contains(i)))
        {
            yield return new ValidationResult($"'{index}' isn't a known index. Use {string.Join(", ", KnownIndexes)}.", [nameof(Indexes)]);
        }
    }
}
