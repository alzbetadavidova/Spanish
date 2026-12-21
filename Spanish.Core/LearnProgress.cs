using System.Text.Json.Serialization;

namespace Spanish.Core;

public record AnswerRecord(DateTime At, bool Correct);

public class LearnProgress
{
    public const int WindowSize = 10;

    /// <summary>
    /// How long to leave a word alone, by how many times running it has been answered right. A right
    /// answer climbs a step, a wrong one drops back to the first, where the word comes round again
    /// within the same sitting. The steps roughly double, which is where a scheduler lands when it is
    /// aiming to ask a word just before it would have been forgotten; waiting that long is the whole
    /// reason spacing beats cramming, so the gaps have to be allowed to get genuinely long.
    /// </summary>
    public static readonly IReadOnlyList<TimeSpan> Intervals =
    [
        TimeSpan.FromMinutes(10),
        TimeSpan.FromDays(1),
        TimeSpan.FromDays(3),
        TimeSpan.FromDays(7),
        TimeSpan.FromDays(16),
        TimeSpan.FromDays(35),
        TimeSpan.FromDays(75),
        TimeSpan.FromDays(160)
    ];

    // The setter replaces null (possible in hand-edited JSON) with an empty list.
    private List<AnswerRecord> _recent = [];
    public List<AnswerRecord> Recent { get => _recent; set => _recent = value ?? []; }

    public int Attempts { get; set; }

    // The setter clamps, because a hand-edited file may name a step that does not exist.
    private int _strength;

    /// <summary>How far up <see cref="Intervals"/> the word has climbed. Zero while it is being learned or has just been missed.</summary>
    public int Strength
    {
        get => _strength;
        set => _strength = Math.Clamp(value, 0, Intervals.Count - 1);
    }

    /// <summary>When the word is worth asking again. Null until it has been answered once.</summary>
    public DateTime? DueAt { get; set; }

    /// <summary>When the word was first answered. Null until then; this is what counts the day's new words.</summary>
    public DateTime? FirstSeen { get; set; }

    /// <summary>Accuracy over the last <see cref="WindowSize"/> answers, or null when never practiced.</summary>
    [JsonIgnore]
    public double? Index => Recent.Count == 0 ? null : (double)Recent.Count(r => r.Correct) / Recent.Count;

    [JsonIgnore]
    public DateTime? LastPracticed => Recent.Count == 0 ? null : Recent.Max(r => r.At);

    /// <summary>
    /// Whether the word is worth asking at <paramref name="now"/>. A word answered before this app
    /// kept due dates carries none, and counts as due: nothing better is known about it.
    /// </summary>
    /// <param name="stretch">How many times the usual wait to leave the word alone; more than once for a word that
    /// follows a rule the user knows.</param>
    public bool IsDue(DateTime now, int stretch = 1) => Attempts > 0 && (StretchedDueAt(stretch) is not { } due || due <= now);

    /// <summary>
    /// How long the word has been waiting past its due date, so the longest-waiting one is asked
    /// first. Zero when it is not due, and for a word that carries no due date at all.
    /// </summary>
    public TimeSpan Overdue(DateTime now, int stretch = 1)
    {
        if (!IsDue(now, stretch) || StretchedDueAt(stretch) is not { } due)
        {
            return TimeSpan.Zero;
        }

        return now - due;
    }

    /// <summary>
    /// The due date with the wait that led to it taken <paramref name="stretch"/> times; null without a due date.
    /// Stops at the latest date there is, which a hand-edited file may already use to mean "never".
    /// </summary>
    private DateTime? StretchedDueAt(int stretch)
    {
        if (DueAt is not { } due)
        {
            return null;
        }
        var extra = Intervals[Strength] * (Math.Max(1, stretch) - 1);
        return DateTime.MaxValue - due < extra ? DateTime.MaxValue : due + extra;
    }

    /// <summary>
    /// The share of right answers among the recent answers of <paramref name="parts"/>, e.g. the two parts of a
    /// split tense; null when there are none. For one progress it is its <see cref="Index"/>.
    /// </summary>
    public static double? IndexOf(IEnumerable<LearnProgress> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var recent = parts.SelectMany(p => p.Recent).ToList();
        return recent.Count == 0 ? null : (double)recent.Count(r => r.Correct) / recent.Count;
    }

    public void Record(bool correct, DateTime at)
    {
        Recent.Add(new AnswerRecord(at, correct));
        if (Recent.Count > WindowSize)
        {
            Recent.RemoveAt(0);
        }
        Attempts++;
        FirstSeen ??= at;
        Strength = correct ? Strength + 1 : 0;
        DueAt = at + Intervals[Strength];
    }
}
