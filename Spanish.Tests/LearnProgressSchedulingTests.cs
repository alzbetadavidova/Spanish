using Spanish.Core;

namespace Spanish.Tests;

public class LearnProgressSchedulingTests
{
    private static readonly DateTime At = new(2026, 9, 21, 10, 0, 0);

    private static LearnProgress Practiced(int rightAnswersInARow)
    {
        var progress = new LearnProgress();
        for (var i = 0; i < rightAnswersInARow; i++)
        {
            progress.Record(true, At);
        }

        return progress;
    }

    [Test]
    public void Record_TheFirstRightAnswer_ClimbsAStepAndIsDueADayLater()
    {
        var progress = new LearnProgress();

        progress.Record(true, At);

        Assert.Multiple(() =>
        {
            Assert.That(progress.Strength, Is.EqualTo(1));
            Assert.That(progress.DueAt, Is.EqualTo(At.AddDays(1)));
        });
    }

    [Test]
    public void Record_TheFirstWrongAnswer_StaysOnTheFirstStepAndComesBackSoon()
    {
        var progress = new LearnProgress();

        progress.Record(false, At);

        Assert.Multiple(() =>
        {
            Assert.That(progress.Strength, Is.EqualTo(0));
            Assert.That(progress.DueAt, Is.EqualTo(At.AddMinutes(10)));
        });
    }

    [TestCase(1, 1)]
    [TestCase(2, 3)]
    [TestCase(3, 7)]
    [TestCase(4, 16)]
    [TestCase(5, 35)]
    [TestCase(6, 75)]
    [TestCase(7, 160)]
    public void Record_RightAnswersInARow_LengthenTheWait(int rightAnswers, int daysUntilDue)
    {
        var progress = Practiced(rightAnswers);

        Assert.That(progress.DueAt, Is.EqualTo(At.AddDays(daysUntilDue)));
    }

    [Test]
    public void Record_MoreRightAnswersThanThereAreSteps_StaysOnTheLastOne()
    {
        var progress = Practiced(LearnProgress.Intervals.Count + 5);

        Assert.Multiple(() =>
        {
            Assert.That(progress.Strength, Is.EqualTo(LearnProgress.Intervals.Count - 1));
            Assert.That(progress.DueAt, Is.EqualTo(At + LearnProgress.Intervals[^1]));
        });
    }

    [Test]
    public void Record_AWrongAnswerAfterAStreak_DropsAllTheWayBack()
    {
        var progress = Practiced(4);

        progress.Record(false, At.AddDays(20));

        Assert.Multiple(() =>
        {
            Assert.That(progress.Strength, Is.EqualTo(0));
            Assert.That(progress.DueAt, Is.EqualTo(At.AddDays(20).AddMinutes(10)));
        });
    }

    [Test]
    public void Record_TheFirstAnswer_SetsFirstSeenAndLaterOnesLeaveItAlone()
    {
        var progress = new LearnProgress();

        progress.Record(false, At);
        progress.Record(true, At.AddDays(3));

        Assert.That(progress.FirstSeen, Is.EqualTo(At));
    }

    [Test]
    public void FirstSeen_NeverAnswered_IsNull()
    {
        Assert.That(new LearnProgress().FirstSeen, Is.Null);
    }

    [TestCase(-5, 0)]
    [TestCase(0, 0)]
    [TestCase(3, 3)]
    [TestCase(99, 7)]
    public void Strength_OutsideTheLadder_IsClamped(int written, int expected)
    {
        // A hand-edited file may name a step that does not exist.
        var progress = new LearnProgress { Strength = written };

        Assert.That(progress.Strength, Is.EqualTo(expected));
    }

    [Test]
    public void IsDue_NeverAnswered_IsNot()
    {
        Assert.That(new LearnProgress().IsDue(At), Is.False);
    }

    [Test]
    public void IsDue_BeforeItsDueDate_IsNot()
    {
        var progress = Practiced(1);

        Assert.That(progress.IsDue(At.AddHours(23)), Is.False);
    }

    [Test]
    public void IsDue_OnAndAfterItsDueDate_Is()
    {
        var progress = Practiced(1);

        Assert.Multiple(() =>
        {
            Assert.That(progress.IsDue(At.AddDays(1)), Is.True);
            Assert.That(progress.IsDue(At.AddDays(4)), Is.True);
        });
    }

    [Test]
    public void IsDue_AnsweredButCarryingNoDueDate_Is()
    {
        // What a file written before the app kept due dates looks like.
        var progress = new LearnProgress { Attempts = 3, Recent = [new AnswerRecord(At, true)] };

        Assert.Multiple(() =>
        {
            Assert.That(progress.DueAt, Is.Null);
            Assert.That(progress.IsDue(At), Is.True);
        });
    }

    [Test]
    public void Overdue_NotDue_IsNothing()
    {
        var progress = Practiced(1);

        Assert.That(progress.Overdue(At.AddHours(1)), Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void Overdue_PastItsDueDate_IsHowLongItHasWaited()
    {
        var progress = Practiced(1);

        Assert.That(progress.Overdue(At.AddDays(4)), Is.EqualTo(TimeSpan.FromDays(3)));
    }

    [Test]
    public void IsDue_Stretched_WaitsThatManyTimesTheInterval()
    {
        // Right once: due a day later, or three days later when stretched three times.
        var progress = Practiced(1);

        Assert.Multiple(() =>
        {
            Assert.That(progress.IsDue(At.AddDays(2), 3), Is.False);
            Assert.That(progress.IsDue(At.AddDays(3), 3), Is.True);
            Assert.That(progress.Overdue(At.AddDays(4), 3), Is.EqualTo(TimeSpan.FromDays(1)));
            Assert.That(progress.Overdue(At.AddDays(2), 3), Is.EqualTo(TimeSpan.Zero));
        });
    }

    [TestCase(0)]
    [TestCase(-2)]
    public void IsDue_StretchBelowOne_IsTheUsualWait(int stretch)
    {
        var progress = Practiced(1);

        Assert.That(progress.IsDue(At.AddDays(1), stretch), Is.True);
    }

    [Test]
    public void IsDue_StretchedWithoutDueDate_IsTrue()
    {
        var progress = new LearnProgress { Attempts = 1, Recent = [new AnswerRecord(At, true)] };

        Assert.Multiple(() =>
        {
            Assert.That(progress.IsDue(At, 3), Is.True);
            Assert.That(progress.Overdue(At.AddDays(9), 3), Is.EqualTo(TimeSpan.Zero));
        });
    }

    [Test]
    public void IsDue_StretchedPastTheEndOfTime_IsNeverDue()
    {
        // A hand-edited file may set the latest date there is to mean "never"; stretching must keep it that way.
        var progress = new LearnProgress { Attempts = 1, Strength = 7, DueAt = DateTime.MaxValue };

        Assert.Multiple(() =>
        {
            Assert.That(progress.IsDue(At, 3), Is.False);
            Assert.That(progress.Overdue(At, 3), Is.EqualTo(TimeSpan.Zero));
        });
    }

    [Test]
    public void Overdue_AnsweredButCarryingNoDueDate_IsNothing()
    {
        // It counts as due, but there is no date to measure the wait from.
        var progress = new LearnProgress { Attempts = 1, Recent = [new AnswerRecord(At, true)] };

        Assert.That(progress.Overdue(At.AddDays(400)), Is.EqualTo(TimeSpan.Zero));
    }
}
