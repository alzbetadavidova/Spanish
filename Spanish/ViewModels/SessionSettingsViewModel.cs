using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spanish.Core;

namespace Spanish.ViewModels;

public partial class SessionSettingsViewModel : ObservableObject
{
    private readonly LearnLibrary _library;

    /// <summary>
    /// The appearance picker rides along in this pane because it is where a user looks for
    /// settings, but it is deliberately not part of the staged session settings: it applies at
    /// once and is untouched by Reset and Start session.
    /// </summary>
    public AppearanceViewModel Appearance { get; }

    /// <summary>The daily reminder rides along for the same reason, and like Appearance applies at once.</summary>
    public ReminderViewModel Reminder { get; }

    public SessionSettingsViewModel(LearnLibrary library, SessionSettings settings, AppearanceViewModel appearance,
        ReminderViewModel reminder)
    {
        Appearance = appearance;
        Reminder = reminder;
        _library = library;
        Load(settings);
    }

    public static IReadOnlyList<Option<SessionOrder>> Orders { get; } =
    [
        new(SessionOrder.LeastLearned, "Least learned first"),
        new(SessionOrder.LeastRecentlyPracticed, "Least recently practiced"),
        new(SessionOrder.Random, "Random")
    ];

    /// <summary>
    /// The cap on words met for the first time in a day. Ten is the default because three scenarios
    /// a word already makes that thirty first meetings, which is a full session before any review.
    /// </summary>
    public static IReadOnlyList<Option<int?>> NewWordLimits { get; } =
    [
        new(0, "None, review only"),
        new(5, "5 a day"),
        new(SessionSettings.DefaultNewWordsPerDay, "10 a day"),
        new(20, "20 a day"),
        new(null, "No limit")
    ];

    public static IReadOnlyList<Option<Direction>> Directions { get; } =
    [
        new(Direction.Mixed, "Mixed"),
        new(Direction.EnglishToSpanish, "English to Spanish"),
        new(Direction.SpanishToEnglish, "Spanish to English")
    ];

    public ObservableCollection<ToggleOption<ScenarioType>> NounScenarios { get; } = [];
    public ObservableCollection<ToggleOption<ScenarioType>> VerbScenarios { get; } = [];
    public ObservableCollection<ToggleOption<ScenarioType>> AdjectiveScenarios { get; } = [];
    public ObservableCollection<ToggleOption<ScenarioType>> PrepositionScenarios { get; } = [];
    public ObservableCollection<ToggleOption<ScenarioType>> NumeralScenarios { get; } = [];
    public ObservableCollection<ToggleOption<string>> Topics { get; } = [];

    [ObservableProperty]
    private bool _includeNouns;

    [ObservableProperty]
    private bool _includeVerbs;

    [ObservableProperty]
    private bool _includeAdjectives;

    [ObservableProperty]
    private bool _includePrepositions;

    [ObservableProperty]
    private bool _includeNumerals;

    [ObservableProperty]
    private Option<SessionOrder> _selectedOrder = Orders[0];

    [ObservableProperty]
    private Option<int?> _selectedNewWordLimit = DefaultNewWordLimit;

    [ObservableProperty]
    private Option<Direction> _selectedDirection = Directions[0];

    [ObservableProperty]
    private int _matchCount;

    public string MatchText => MatchCount == 1 ? "1 exercise matches" : $"{MatchCount} exercises match";

    public SessionSettings ToSettings() => new()
    {
        IncludeNouns = IncludeNouns,
        IncludeVerbs = IncludeVerbs,
        IncludeAdjectives = IncludeAdjectives,
        IncludePrepositions = IncludePrepositions,
        IncludeNumerals = IncludeNumerals,
        NounScenarioTypes = Selected(NounScenarios),
        VerbScenarioTypes = Selected(VerbScenarios),
        AdjectiveScenarioTypes = Selected(AdjectiveScenarios),
        PrepositionScenarioTypes = Selected(PrepositionScenarios),
        NumeralScenarioTypes = Selected(NumeralScenarios),
        // Every scenario was on offer here, so a new one left unticked stays unticked.
        ScenariosVersion = SessionSettings.CurrentScenariosVersion,
        Topics = Selected(Topics),
        Order = SelectedOrder.Value,
        NewWordsPerDay = SelectedNewWordLimit.Value,
        Direction = SelectedDirection.Value
    };

    [RelayCommand]
    private void Reset() => Load(new SessionSettings());

    /// <summary>Rebuilds the topic chips after the library changed, keeping the selection.</summary>
    public void RefreshTopics()
    {
        var selected = Selected(Topics);
        FillTopics(selected);
        UpdateMatchCount();
    }

    /// <summary>Follows a topic rename that already happened in the library, keeping the selection.</summary>
    public void RenameTopic(string oldName, string newName)
    {
        var selected = Selected(Topics)
            .Select(t => string.Equals(t, oldName, StringComparison.OrdinalIgnoreCase) ? newName : t)
            .ToList();
        FillTopics(selected);
        UpdateMatchCount();
    }

    /// <summary>Shows <paramref name="settings"/>, discarding unapplied edits.</summary>
    public void Load(SessionSettings settings)
    {
        IncludeNouns = settings.IncludeNouns;
        IncludeVerbs = settings.IncludeVerbs;
        IncludeAdjectives = settings.IncludeAdjectives;
        IncludePrepositions = settings.IncludePrepositions;
        IncludeNumerals = settings.IncludeNumerals;
        SelectedOrder = Orders.First(o => o.Value == settings.Order);
        // A hand-edited file may name a limit the dropdown does not offer; fall back to the default.
        SelectedNewWordLimit = NewWordLimits.FirstOrDefault(l => l.Value == settings.NewWordsPerDay)
                               ?? DefaultNewWordLimit;
        SelectedDirection = Directions.First(d => d.Value == settings.Direction);
        Fill(NounScenarios, new Noun().SupportedScenarios, settings.NounScenarioTypes);
        Fill(VerbScenarios, new Verb().SupportedScenarios, settings.VerbScenarioTypes);
        Fill(AdjectiveScenarios, new Adjective().SupportedScenarios, settings.AdjectiveScenarioTypes);
        Fill(PrepositionScenarios, new Preposition().SupportedScenarios, settings.PrepositionScenarioTypes);
        Fill(NumeralScenarios, Numeral.ScenarioTypes, settings.NumeralScenarioTypes);
        FillTopics(settings.Topics);
        UpdateMatchCount();
    }

    private void Fill(ObservableCollection<ToggleOption<ScenarioType>> target,
        IReadOnlyList<ScenarioType> all, IReadOnlyList<ScenarioType> selected)
    {
        target.Clear();
        foreach (var type in all)
        {
            target.Add(Watch(new ToggleOption<ScenarioType>(type, DisplayNames.Scenario(type), selected.Contains(type))));
        }
    }

    private void FillTopics(IReadOnlyList<string> selected)
    {
        Topics.Clear();
        foreach (var topic in _library.Topics.Order())
        {
            Topics.Add(Watch(new ToggleOption<string>(topic, topic, selected.Contains(topic, StringComparer.OrdinalIgnoreCase))));
        }
    }

    private ToggleOption<T> Watch<T>(ToggleOption<T> option)
    {
        option.PropertyChanged += OnOptionChanged;
        return option;
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs e) => UpdateMatchCount();

    partial void OnIncludeNounsChanged(bool value) => UpdateMatchCount();
    partial void OnIncludeVerbsChanged(bool value) => UpdateMatchCount();
    partial void OnIncludeAdjectivesChanged(bool value) => UpdateMatchCount();
    partial void OnIncludePrepositionsChanged(bool value) => UpdateMatchCount();
    partial void OnIncludeNumeralsChanged(bool value) => UpdateMatchCount();
    partial void OnMatchCountChanged(int value) => OnPropertyChanged(nameof(MatchText));

    private void UpdateMatchCount() => MatchCount = LearnSession.GetExercises(_library, ToSettings()).Count;

    private static Option<int?> DefaultNewWordLimit =>
        NewWordLimits.First(l => l.Value == SessionSettings.DefaultNewWordsPerDay);

    private static List<T> Selected<T>(IEnumerable<ToggleOption<T>> options) =>
        options.Where(o => o.IsSelected).Select(o => o.Value).ToList();
}
