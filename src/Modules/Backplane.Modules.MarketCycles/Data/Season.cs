namespace Backplane.Modules.MarketCycles.Data;

/// <summary>A business-cycle phase described as a season, so a reading makes sense at a glance.</summary>
internal sealed record Season(string Name, string Tagline, string Description, string Thrives, string Lags)
{
    public static Season Of(CyclePhase phase) => phase switch
    {
        CyclePhase.Early => new(
            "Spring",
            "New growth. The recovery is taking root.",
            "Recovery: growth speeds up from a low, policy is easy and credit spreads narrow from wide levels.",
            "Early cyclicals: consumer discretionary, financials, real estate, industrials",
            "Defensives such as utilities, staples and health care"),
        CyclePhase.Mid => new(
            "Summer",
            "Full bloom. The expansion is steady and broad.",
            "Expansion: growth is positive and steady, inflation is contained and policy is roughly neutral.",
            "Growth and quality: technology, communication services, industrials",
            "Materials and utilities"),
        CyclePhase.Late => new(
            "Autumn",
            "Harvest time. Growth has peaked and inflation runs warm.",
            "Overheating: growth slows from a high level, inflation and rates are elevated and the yield curve is flat or inverted.",
            "Real assets and defensives: energy, materials, staples, health care, utilities, cash",
            "Long-duration growth such as technology and consumer discretionary"),
        CyclePhase.Recession => new(
            "Winter",
            "Dormant. Output and jobs contract.",
            "Contraction: output and jobs fall, credit is stressed and the central bank is easing.",
            "Staples, utilities, health care, Treasuries, cash",
            "Cyclicals such as industrials, technology, financials and real estate"),
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };
}
