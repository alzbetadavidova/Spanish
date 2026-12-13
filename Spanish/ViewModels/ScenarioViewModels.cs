using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spanish.Core;

namespace Spanish.ViewModels;


/// <summary>
/// What the previous question turned out to be, for the tile above the answer box. Filled in only
/// by exercises where "what you put" and "what was right" are both meaningful strings; a card is
/// self-assessed and an endings drill has six answers at once, so those leave it null and the tile
/// stays hidden rather than inventing something to say.
/// </summary>
/// <param name="Correct">Whether the answer counted as right.</param>
/// <param name="Expected">The answer that was wanted.</param>
/// <param name="Given">What the user actually typed; empty when they gave up.</param>
public sealed record AnswerRecap(bool Correct, string Expected, string Given)
{
    /// <summary>The second line of the tile, phrased so that giving up reads as giving up rather
    /// than as an empty answer.</summary>
    public string Summary => Correct
        ? "you had it"
        : string.IsNullOrWhiteSpace(Given) ? "you skipped it" : $"you put {Given}";
}
public abstract partial class ScenarioViewModel(Scenario scenario, Func<Scenario, bool, Task> onCompleted) : ObservableObject
{
    public Scenario Scenario { get; } = scenario;

    public abstract string Heading { get; }

    /// <summary>Why the word breaks the usual rules; shown once the user answered.</summary>
    public IReadOnlyList<string> Notes { get; } = scenario.Notes.Select(n => n.Reason).ToList();
    public bool HasNotes => Notes.Count > 0;

    /// <summary>All forms of the verb in a conjugation exercise, shown after a wrong answer; null for other exercises.</summary>
    public VerbFormsTableViewModel? VerbForms { get; } =
        scenario is { Unit: Verb verb } && scenario.Type.IsConjugation() ? new VerbFormsTableViewModel(verb) : null;

    /// <summary>What this question turned out to be, once answered. Null where a recap would be
    /// meaningless - see AnswerRecap.</summary>
    public virtual AnswerRecap? Recap => null;

    /// <summary>
    /// How the question before this one went, for the tile above the answer box. The session sets
    /// it when it hands the scenario over, so a view can reach it from its own DataContext instead
    /// of climbing the visual tree; null on the first question of a session.
    /// </summary>
    public AnswerRecap? PreviousAnswer { get; set; }

    /// <summary>True once the answer was handed over; further input is ignored.</summary>
    public bool IsCompleted { get; private set; }

    protected async Task CompleteAsync(bool correct)
    {
        if (IsCompleted)
        {
            return;
        }
        IsCompleted = true;
        await onCompleted(Scenario, correct);
    }

    public static ScenarioViewModel Create(Scenario scenario, Func<Scenario, bool, Task> onCompleted) => scenario switch
    {
        CardScenario card => new CardScenarioViewModel(card, onCompleted),
        TypedScenario typed => new TypedScenarioViewModel(typed, onCompleted),
        EndingsScenario endings => new EndingsScenarioViewModel(endings, onCompleted),
        GenderScenario gender => new GenderScenarioViewModel(gender, onCompleted),
        _ => throw new ArgumentException($"Unsupported scenario {scenario.GetType().Name}.", nameof(scenario))
    };

    protected static string DirectionLabel(Direction direction) =>
        direction == Direction.EnglishToSpanish ? "English to Spanish" : "Spanish to English";
}

public partial class CardScenarioViewModel(CardScenario scenario, Func<Scenario, bool, Task> onCompleted)
    : ScenarioViewModel(scenario, onCompleted)
{
    public override string Heading => $"Card · {DirectionLabel(scenario.Direction)}";
    public string Front => scenario.Front;
    public string Back => scenario.Back;
    public string? BackDetail => scenario.BackDetail;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KnewItCommand), nameof(DidNotKnowCommand))]
    [NotifyPropertyChangedFor(nameof(ShowNotes))]
    private bool _isFlipped;

    public bool ShowNotes => IsFlipped && HasNotes;

    [RelayCommand]
    private void Flip() => IsFlipped = true;

    [RelayCommand(CanExecute = nameof(IsFlipped))]
    private Task KnewIt() => CompleteAsync(true);

    [RelayCommand(CanExecute = nameof(IsFlipped))]
    private Task DidNotKnow() => CompleteAsync(false);
}

public partial class TypedScenarioViewModel(TypedScenario scenario, Func<Scenario, bool, Task> onCompleted)
    : ScenarioViewModel(scenario, onCompleted)
{
    public override string Heading => scenario.Instruction;
    public string Prompt => scenario.Prompt;
    public string? PromptDetail => scenario.PromptDetail;

    [ObservableProperty]
    private string _answer = string.Empty;

    [ObservableProperty]
    private string? _validationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChecked), nameof(IsNotChecked), nameof(IsCorrect), nameof(IsIncorrect), nameof(Feedback),
        nameof(ShowNotes), nameof(ShowVerbForms), nameof(Recap))]
    [NotifyCanExecuteChangedFor(nameof(RevealCommand))]
    private AnswerResult? _result;

    public bool IsChecked => Result is not null;

    /// <summary>Nothing has been answered yet, so giving up is still on offer.</summary>
    public bool IsNotChecked => Result is null;
    public bool ShowNotes => IsChecked && HasNotes;
    public bool IsCorrect => Result?.IsCorrect == true;
    public bool IsIncorrect => Result is { IsCorrect: false };
    public bool ShowVerbForms => IsIncorrect && VerbForms is not null;

    public string? Feedback => Result switch
    {
        null => null,
        { Outcome: AnswerOutcome.Correct } => "Correct",
        { Outcome: AnswerOutcome.CorrectWithAccentHint } r => $"Correct. Watch the accent: {r.ExpectedAnswer}",
        var r => $"The answer is {r.ExpectedAnswer}"
    };

    /// <summary>
    /// Typing is the one exercise where both halves of a recap are real strings the user chose,
    /// so this is where the tile above the answer box gets its content.
    /// </summary>
    public override AnswerRecap? Recap =>
        Result is null ? null : new AnswerRecap(Result.IsCorrect, Result.ExpectedAnswer, Answer);

    partial void OnAnswerChanged(string value) => ValidationMessage = null;

    /// <summary>Enter: checks the answer, or moves on when it was already checked.</summary>
    [RelayCommand]
    private async Task Submit()
    {
        if (Result is not null)
        {
            await CompleteAsync(Result.IsCorrect);
            return;
        }
        if (string.IsNullOrWhiteSpace(Answer))
        {
            ValidationMessage = "Type an answer first.";
            return;
        }
        Result = AnswerChecker.Check(Answer, scenario.ExpectedAnswers);
    }

    /// <summary>
    /// Gives up on the question: shows the answer and counts it wrong, so a word you do not know
    /// can be moved past without typing nonsense at it. The card exercise calls its equivalent
    /// DidNotKnow and finishes straight away; here the answer is revealed first, as a wrong guess
    /// would be, so the correction is still read before moving on.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsNotChecked))]
    private void Reveal() =>
        // An empty answer is incorrect by definition, and Check is already the one place deciding
        // which of several accepted answers is the one worth showing.
        Result = AnswerChecker.Check(null, scenario.ExpectedAnswers);
}

/// <summary>One person of an endings exercise: the root is shown, the ending is typed.</summary>
public partial class EndingRowViewModel(EndingRow row) : ObservableObject
{
    public string Person => row.Person;
    public string Root => row.Root;
    public string Placeholder => row.HasRoot ? "ending" : "whole form";

    /// <summary>What a screen reader announces for the answer box: "yo, habl…" or "yo, whole form".</summary>
    public string AccessibleName => row.HasRoot ? $"{row.Person}, {row.Root}…" : $"{row.Person}, whole form";

    [ObservableProperty]
    private string _answer = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChecked), nameof(IsCorrect), nameof(IsIncorrect), nameof(HasAccentHint), nameof(Feedback),
        nameof(AccessibleFeedback))]
    private AnswerResult? _result;

    public bool IsChecked => Result is not null;
    public bool IsCorrect => Result?.IsCorrect == true;
    public bool IsIncorrect => Result is { IsCorrect: false };
    public bool HasAccentHint => Result?.Outcome == AnswerOutcome.CorrectWithAccentHint;

    /// <summary>A tick when right; the whole form when the accents differ or (after an arrow) when wrong.</summary>
    public string? Feedback => Result?.Outcome switch
    {
        null => null,
        AnswerOutcome.Correct => "✓",
        AnswerOutcome.CorrectWithAccentHint => $"✓ {row.Form}",
        _ => $"→ {row.Form}"
    };

    /// <summary><see cref="Feedback"/> in words, for screen readers that skip the symbols.</summary>
    public string? AccessibleFeedback => Result?.Outcome switch
    {
        null => null,
        AnswerOutcome.Correct => "correct",
        AnswerOutcome.CorrectWithAccentHint => $"correct, watch the accent: {row.Form}",
        _ => $"wrong, the answer is {row.Form}"
    };

    public void Check() => Result = AnswerChecker.Check(Answer, row.ExpectedAnswers);
}

public partial class EndingsScenarioViewModel : ScenarioViewModel
{
    private readonly EndingsScenario _scenario;
    private readonly List<EndingRowViewModel> _rows;

    public EndingsScenarioViewModel(EndingsScenario scenario, Func<Scenario, bool, Task> onCompleted)
        : base(scenario, onCompleted)
    {
        _scenario = scenario;
        _rows = scenario.Rows.Select(r => new EndingRowViewModel(r)).ToList();
        foreach (var row in _rows)
        {
            row.PropertyChanged += OnRowChanged;
        }
    }

    public override string Heading => _scenario.Instruction;
    public string Prompt => _scenario.Prompt;
    public string? PromptDetail => _scenario.PromptDetail;
    public IReadOnlyList<EndingRowViewModel> Rows => _rows;

    [ObservableProperty]
    private string? _validationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCorrect), nameof(IsIncorrect), nameof(Feedback), nameof(ShowNotes), nameof(ShowVerbForms), nameof(Recap))]
    private bool _isChecked;

    public bool ShowNotes => IsChecked && HasNotes;
    public bool IsCorrect => IsChecked && Rows.All(r => r.IsCorrect);
    public bool IsIncorrect => IsChecked && !IsCorrect;
    public bool ShowVerbForms => IsIncorrect && VerbForms is not null;

    public string? Feedback => !IsChecked
        ? null
        : IsIncorrect
            ? $"{Rows.Count(r => r.IsCorrect)} of {Rows.Count} correct"
            : Rows.Any(r => r.HasAccentHint)
                ? "Correct. Watch the accents"
                : "Correct";

    /// <summary>
    /// Where Enter moves from <paramref name="current"/>: the next empty row (wrapping around), or null
    /// when the other rows are filled and Enter should submit. Checked answers are all filled.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="current"/> is not one of <see cref="Rows"/>.</exception>
    public EndingRowViewModel? NextEmptyRow(EndingRowViewModel current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var index = _rows.IndexOf(current);
        if (index < 0)
        {
            throw new ArgumentException("The row is not part of this exercise.", nameof(current));
        }
        for (var step = 1; step < _rows.Count; step++)
        {
            var next = _rows[(index + step) % _rows.Count];
            if (string.IsNullOrWhiteSpace(next.Answer))
            {
                return next;
            }
        }
        return null;
    }

    /// <summary>Enter: checks the endings, or moves on when they were already checked.</summary>
    [RelayCommand]
    private async Task Submit()
    {
        if (IsChecked)
        {
            await CompleteAsync(IsCorrect);
            return;
        }
        if (Rows.Any(r => string.IsNullOrWhiteSpace(r.Answer)))
        {
            ValidationMessage = "Fill in every ending first.";
            return;
        }
        foreach (var row in Rows)
        {
            row.Check();
        }
        IsChecked = true;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EndingRowViewModel.Answer))
        {
            ValidationMessage = null;
        }
    }
}

public partial class GenderScenarioViewModel(GenderScenario scenario, Func<Scenario, bool, Task> onCompleted)
    : ScenarioViewModel(scenario, onCompleted)
{
    public static IReadOnlyList<Option<Article>> Articles { get; } =
    [
        new(Article.El, "el"), new(Article.La, "la"), new(Article.Los, "los"), new(Article.Las, "las")
    ];

    public override string Heading => "Pick the article";
    public string Word => scenario.Word;
    public string Translation => scenario.Noun.TranslationDisplay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChecked), nameof(IsCorrect), nameof(IsIncorrect), nameof(Feedback), nameof(ShowNotes))]
    private Article? _chosen;

    public bool IsChecked => Chosen is not null;
    public bool ShowNotes => IsChecked && HasNotes;
    public bool IsCorrect => Chosen == scenario.Expected;
    public bool IsIncorrect => IsChecked && !IsCorrect;

    public string? Feedback => Chosen is null
        ? null
        : IsCorrect
            ? $"Correct: {scenario.Expected.ToText()} {Word}"
            : $"It's {scenario.Expected.ToText()} {Word}";

    [RelayCommand]
    private void Choose(Article article) => Chosen ??= article;

    /// <summary>Enter: moves on once an article was chosen.</summary>
    [RelayCommand]
    private Task Submit() => Chosen is null ? Task.CompletedTask : CompleteAsync(IsCorrect);
}
