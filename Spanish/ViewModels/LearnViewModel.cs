using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spanish.Core;

namespace Spanish.ViewModels;

public partial class LearnViewModel : ObservableObject, IPage
{
    public const string SettingsTarget = "settings";

    private readonly LibraryContext _context;
    private readonly IFileStore<SessionSettings> _settingsStore;
    private readonly ScenarioFactory _factory;
    private readonly IRandomSource _random;
    private readonly IClock _clock;
    private LearnSession _session;
    private bool _settingsNeedSaving;

    /// <summary>
    /// The user's own settings, the ones saved to disk. They are what the session runs on, except
    /// while a suggested session runs on its own; then they wait here, untouched, to come back to.
    /// </summary>
    private SessionSettings _saved;

    public LearnViewModel(LibraryContext context, IFileStore<SessionSettings> settingsStore, SessionSettings settings,
        IRandomSource random, IClock clock, AppearanceViewModel appearance, ReminderViewModel reminder)
    {
        _context = context;
        _settingsStore = settingsStore;
        _random = random;
        _clock = clock;
        _factory = new ScenarioFactory(random, context.Library);

        // Saved settings may name topics that were deleted since.
        _saved = settings.WithTopicsFrom(context.Library.Topics);
        _settingsNeedSaving = !ReferenceEquals(_saved, settings);
        Settings = new SessionSettingsViewModel(context.Library, _saved, appearance, reminder);
        Settings.PropertyChanged += OnSettingsPropertyChanged;
        _session = CreateSession(_saved);

        _context.Changed += OnLibraryChanged;
        _context.TopicRenamed += OnTopicRenamed;
        // Library changes (topic renames, deletes) can change the settings; save them together.
        _context.AddSaveParticipant(SaveSettingsIfNeededAsync);
        ShowNext();
    }

    public SessionSettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(IsNothingToPractice), nameof(IsSuggestionDone))]
    private ScenarioViewModel? _currentScenario;

    [ObservableProperty]
    private bool _isSettingsOpen;

    [ObservableProperty]
    private bool _isSuggestionsOpen;

    /// <summary>The suggestions as they stood when the panel was last opened.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSuggestions))]
    private IReadOnlyList<SessionSuggestion> _suggestions = [];

    /// <summary>The suggestion the running session came from; null for the user's own session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNothingToPractice), nameof(IsSuggestionDone), nameof(IsSuggestionActive), nameof(SummaryChips))]
    private SessionSuggestion? _activeSuggestion;

    /// <summary>
    /// How the previous question went, shown above the answer box. It survives into the next
    /// question on purpose - that is the whole point of it - and is cleared when a new session
    /// starts, since it would otherwise describe a question from a different set of settings.
    /// </summary>
    [ObservableProperty]
    private AnswerRecap? _lastAnswer;

    public bool IsEmpty => CurrentScenario is null;

    /// <summary>The user's own settings match nothing; a finished suggestion is a different message.</summary>
    public bool IsNothingToPractice => IsEmpty && ActiveSuggestion is null;

    /// <summary>A suggested session has nothing left in it.</summary>
    public bool IsSuggestionDone => IsEmpty && ActiveSuggestion is not null;

    /// <summary>A suggested session is running, finished or not.</summary>
    public bool IsSuggestionActive => ActiveSuggestion is not null;

    public bool HasNoSuggestions => Suggestions.Count == 0;

    public string ProgressText => $"{_session.Answered} answered · {_session.CorrectCount} correct";

    public IReadOnlyList<string> SummaryChips =>
        ActiveSuggestion is { } suggestion ? [$"Suggested: {suggestion.Title}"] : BuildSummary(_saved);

    public void OnActivated() => Settings.RefreshTopics();

    /// <summary>Opens the pane showing the user's own settings; unapplied edits from last time are discarded.</summary>
    [RelayCommand]
    private void OpenSettings()
    {
        Settings.Load(_saved);
        // The user may have allowed notifications in system settings since the app started.
        Settings.Reminder.RefreshBlocked();
        IsSuggestionsOpen = false;
        IsSettingsOpen = true;
    }

    [RelayCommand]
    private void CloseSettings() => IsSettingsOpen = false;

    /// <summary>
    /// Closes whichever pane is open, for the phone's Back button: either fills the screen there,
    /// so Back is how a user expects to leave it.
    /// </summary>
    /// <returns>Whether a pane was open, so the view knows not to let Back leave the app.</returns>
    public bool CloseOpenPane()
    {
        if (IsSuggestionsOpen)
        {
            IsSuggestionsOpen = false;
            return true;
        }
        if (IsSettingsOpen)
        {
            IsSettingsOpen = false;
            return true;
        }
        return false;
    }

    /// <summary>Works the suggestions out afresh, since what is due changes by the minute.</summary>
    [RelayCommand]
    public void OpenSuggestions()
    {
        Suggestions = SessionSuggester.Suggest(_context.Library, _saved, _clock.Now);
        IsSettingsOpen = false;
        IsSuggestionsOpen = true;
    }

    [RelayCommand]
    private void CloseSuggestions() => IsSuggestionsOpen = false;

    /// <summary>Runs <paramref name="suggestion"/> in place of the user's session, leaving their settings alone.</summary>
    [RelayCommand]
    private void StartSuggestion(SessionSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        ActiveSuggestion = suggestion;
        Restart(CreateSession(suggestion.Settings, suggestion.Focus));
        IsSuggestionsOpen = false;
    }

    /// <summary>Leaves a suggested session for the user's own one.</summary>
    [RelayCommand]
    private void BackToSession()
    {
        ActiveSuggestion = null;
        Restart(CreateSession(_saved));
    }

    [RelayCommand(CanExecute = nameof(CanStartSession))]
    private async Task StartSession()
    {
        _saved = Settings.ToSettings();
        ActiveSuggestion = null;
        Restart(CreateSession(_saved));
        IsSettingsOpen = false;
        _settingsNeedSaving = true;
        await SaveSettingsIfNeededAsync();
    }

    private bool CanStartSession() => Settings.MatchCount > 0;

    private LearnSession CreateSession(SessionSettings settings, SessionFocus focus = SessionFocus.None) =>
        new(_context.Library, settings, _factory, _random, _clock, focus);

    private void Restart(LearnSession session)
    {
        _session = session;
        LastAnswer = null;
        OnPropertyChanged(nameof(SummaryChips));
        OnPropertyChanged(nameof(ProgressText));
        ShowNext();
    }

    private void ShowNext()
    {
        var scenario = _session.Next();
        var next = scenario is null ? null : ScenarioViewModel.Create(scenario, OnCompletedAsync);
        if (next is not null)
        {
            next.PreviousAnswer = LastAnswer;
        }
        CurrentScenario = next;
    }

    private async Task OnCompletedAsync(Scenario scenario, bool correct)
    {
        // Ignore answers from a scenario that is no longer shown (e.g. replaced by a new session).
        if (!ReferenceEquals(CurrentScenario?.Scenario, scenario))
        {
            return;
        }
        LastAnswer = CurrentScenario?.Recap;
        _session.Record(scenario, correct);
        OnPropertyChanged(nameof(ProgressText));
        ShowNext();
        await _context.SaveAsync(); // also saves pending settings
    }

    private async Task SaveSettingsIfNeededAsync()
    {
        if (!_settingsNeedSaving)
        {
            return;
        }
        var settings = _saved;
        var saved = await _context.RunSaveAsync(SettingsTarget, ct => _settingsStore.SaveAsync(settings, ct));
        // A failed save stays pending and is retried at the next save. Settings changed during the
        // save also stay pending.
        if (saved && ReferenceEquals(settings, _saved))
        {
            _settingsNeedSaving = false;
        }
    }

    // The renamed topic still matches the same words, so the current scenario stays.
    private void OnTopicRenamed(object? sender, TopicRenamedEventArgs e)
    {
        Settings.RenameTopic(e.OldName, e.NewName);
        // A topic suggestion is named after its topic, and the chip shows that name.
        if (ActiveSuggestion is { Kind: SuggestionKind.Topic } topic
            && string.Equals(topic.Title, e.OldName, StringComparison.OrdinalIgnoreCase))
        {
            ActiveSuggestion = topic with { Title = e.NewName };
        }
        ApplySettings(s => s.WithTopicRenamed(e.OldName, e.NewName));
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        Settings.RefreshTopics();
        var topicsChanged = ApplySettings(s => s.WithTopicsFrom(_context.Library.Topics));

        var currentUnit = CurrentScenario?.Scenario.Unit;
        if (topicsChanged || currentUnit is null || !_context.Library.Units.Contains(currentUnit))
        {
            ShowNext();
        }
    }

    /// <summary>
    /// Follows a library change in the user's settings and in the running session's, which differ
    /// while a suggestion runs. Only the user's own are saved.
    /// </summary>
    /// <returns>Whether the running session's settings changed.</returns>
    private bool ApplySettings(Func<SessionSettings, SessionSettings> change)
    {
        var saved = change(_saved);
        if (!ReferenceEquals(saved, _saved))
        {
            _saved = saved;
            _settingsNeedSaving = true;
        }

        var running = ActiveSuggestion is null ? _saved : change(_session.Settings);
        if (ReferenceEquals(running, _session.Settings))
        {
            return false;
        }
        _session.Settings = running;
        OnPropertyChanged(nameof(SummaryChips));
        return true;
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SessionSettingsViewModel.MatchCount))
        {
            StartSessionCommand.NotifyCanExecuteChanged();
        }
    }

    private static List<string> BuildSummary(SessionSettings settings)
    {
        var included = new[]
            {
                (settings.IncludeNouns, WordKind.Noun),
                (settings.IncludeVerbs, WordKind.Verb),
                (settings.IncludeAdjectives, WordKind.Adjective),
                (settings.IncludePrepositions, WordKind.Preposition),
                (settings.IncludeNumerals, WordKind.Numeral)
            }
            .Where(k => k.Item1)
            .Select(k => DisplayNames.Plural(k.Item2))
            .ToList();
        var text = string.Join(", ", included);
        var kinds = text.Length == 0 ? "No word types" : char.ToUpperInvariant(text[0]) + text[1..];
        var topics = settings.Topics.Count == 0 ? "All topics" : $"Topics: {string.Join(", ", settings.Topics)}";
        var order = SessionSettingsViewModel.Orders.First(o => o.Value == settings.Order).Label;
        return [kinds, topics, order];
    }
}
