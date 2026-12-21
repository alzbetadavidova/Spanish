namespace Spanish.Core;

public record ScenarioStat(ScenarioType Type, double? Index, int Attempts);

public record StatsRow(
    LearnUnit Unit,
    double? OverallIndex,
    IReadOnlyList<ScenarioStat> Breakdown,
    int Attempts,
    DateTime? LastPracticed)
{
    public string Word => Unit.BaseValue;
    public WordKind Kind => Unit.Kind;
    public string Translation => Unit.TranslationDisplay;
}

public static class LearnStats
{
    public static IReadOnlyList<StatsRow> Build(LearnLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        return library.Units.Select(BuildRow).ToList();
    }

    public static StatsRow BuildRow(LearnUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var breakdown = unit.SupportedScenarios.Select(t => StatOf(t, unit.ProgressFor(t).ToList())).ToList();
        var lastPracticed = unit.AllProgress.Select(p => p.LastPracticed).Max();
        return new StatsRow(unit, unit.OverallIndex, breakdown, breakdown.Sum(b => b.Attempts), lastPracticed);
    }

    /// <summary>
    /// One scenario's figures, over every part it is practiced in (puedo and podemos), so that a split tense reads as
    /// one row like any other.
    /// </summary>
    private static ScenarioStat StatOf(ScenarioType type, IReadOnlyList<LearnProgress> parts) =>
        new(type, LearnProgress.IndexOf(parts), parts.Sum(p => p.Attempts));
}
