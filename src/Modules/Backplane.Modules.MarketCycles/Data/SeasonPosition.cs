namespace Backplane.Modules.MarketCycles.Data;

/// <summary>Where a set of probabilities sits on the season wheel.</summary>
/// <param name="Phase">The most likely phase.</param>
/// <param name="Label">The season with how far into it we are, such as "Late summer".</param>
/// <param name="Angle">Degrees clockwise from the top of the wheel.</param>
public sealed record SeasonPosition(CyclePhase Phase, string Label, double Angle)
{
    /// <summary>
    /// The leading phase gives the season. The neighbouring phase with more weight says how far into it we are:
    /// Late with a lot of Recession is late autumn, and with a lot of Mid it is early autumn.
    /// </summary>
    public static SeasonPosition Of(PhaseWeights probabilities)
    {
        ArgumentNullException.ThrowIfNull(probabilities);

        var phase = probabilities.Leading;
        var previous = probabilities[(CyclePhase)(((int)phase + 3) % 4)];
        var next = probabilities[(CyclePhase)(((int)phase + 1) % 4)];
        var total = probabilities[phase] + previous + next;
        var offset = total > 0 ? Math.Clamp(90 * (next - previous) / total, -40, 40) : 0;
        var stage = offset switch
        {
            < -12 => "Early",
            > 12 => "Late",
            _ => "Mid",
        };
        return new SeasonPosition(phase, $"{stage} {Season.Of(phase).Name.ToLowerInvariant()}", (CenterAngle(phase) + offset + 360) % 360);
    }

    public static double CenterAngle(CyclePhase phase) => 45 + (90 * (int)phase);
}
