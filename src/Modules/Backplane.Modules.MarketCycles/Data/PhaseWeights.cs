namespace Backplane.Modules.MarketCycles.Data;

/// <summary>One number per phase: votes, or probabilities that add up to 1.</summary>
public sealed record PhaseWeights(double Early = 0, double Mid = 0, double Late = 0, double Recession = 0)
{
    public static IReadOnlyList<CyclePhase> Phases { get; } = Enum.GetValues<CyclePhase>();

    public double this[CyclePhase phase] => phase switch
    {
        CyclePhase.Early => Early,
        CyclePhase.Mid => Mid,
        CyclePhase.Late => Late,
        CyclePhase.Recession => Recession,
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };

    /// <summary>The phase with the highest weight. The earlier phase wins a tie.</summary>
    public CyclePhase Leading => Phases.MaxBy(p => this[p]);

    public static PhaseWeights From(Func<CyclePhase, double> weight) =>
        new(weight(CyclePhase.Early), weight(CyclePhase.Mid), weight(CyclePhase.Late), weight(CyclePhase.Recession));

    public PhaseWeights Normalized()
    {
        var total = Early + Mid + Late + Recession;
        return total > 0 ? From(p => this[p] / total) : this;
    }
}
