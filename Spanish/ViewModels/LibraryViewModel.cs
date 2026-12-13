using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Spanish.Core;

namespace Spanish.ViewModels;

public partial class LibraryViewModel : ObservableObject, IPage
{
    public LibraryViewModel(LibraryContext context)
    {
        Nouns = new WordListViewModel(context, WordKind.Noun);
        Verbs = new WordListViewModel(context, WordKind.Verb);
        Adjectives = new WordListViewModel(context, WordKind.Adjective);
        Prepositions = new WordListViewModel(context, WordKind.Preposition);
        Numerals = new NumeralListViewModel(context.Library);
        Topics = new TopicsViewModel(context);
        // Tabs edit the same library; keep every tab (and open editors) in sync. While the page is
        // hidden (e.g. answers saved on the Learn page) the refresh waits until it is shown again.
        context.Changed += (_, _) =>
        {
            if (IsActive)
            {
                RefreshAll();
            }
        };
    }

    /// <summary>Whether the page is shown.</summary>
    public bool IsActive { get; private set; }

    public WordListViewModel Nouns { get; }
    public WordListViewModel Verbs { get; }
    public WordListViewModel Adjectives { get; }
    public WordListViewModel Prepositions { get; }
    public NumeralListViewModel Numerals { get; }
    public TopicsViewModel Topics { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentList), nameof(AddLabel), nameof(IsAddVisible))]
    private int _selectedTabIndex;

    /// <summary>The word list of the selected tab; null on the numerals and topics tabs.</summary>
    public WordListViewModel? CurrentList => SelectedTabIndex switch
    {
        0 => Nouns,
        1 => Verbs,
        2 => Adjectives,
        3 => Prepositions,
        _ => null
    };

    public bool IsAddVisible => CurrentList is not null;
    public string AddLabel => CurrentList?.AddLabel ?? string.Empty;

    [RelayCommand]
    private void Add() => CurrentList?.AddCommand.Execute(null);

    public void OnActivated()
    {
        IsActive = true;
        RefreshAll();
    }

    public void OnDeactivated() => IsActive = false;

    private void RefreshAll()
    {
        Nouns.Refresh();
        Verbs.Refresh();
        Adjectives.Refresh();
        Prepositions.Refresh();
        Topics.Refresh();
    }
}

/// <summary>Searchable list of one kind of word with an editor for the selected one.</summary>
public partial class WordListViewModel : ObservableObject
{
    private readonly LibraryContext _context;
    private readonly EditorCallbacks _callbacks;
    private bool _restoringSelection;

    public WordListViewModel(LibraryContext context, WordKind kind)
    {
        _context = context;
        Kind = kind;
        _callbacks = new EditorCallbacks(OnSaved, OnDeleted, OnCancelled);
        Refresh();
    }

    public WordKind Kind { get; }
    public string AddLabel => $"Add {DisplayNames.Singular(Kind)}";
    public string SearchPlaceholder => $"Search {DisplayNames.Plural(Kind)}";
    public ObservableCollection<LearnUnit> Items { get; } = [];

    public string CountText
    {
        get
        {
            return Items.Count == 1 ? $"1 {DisplayNames.Singular(Kind)}" : $"{Items.Count} {DisplayNames.Plural(Kind)}";
        }
    }

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private LearnUnit? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    private WordEditorViewModel? _editor;

    public bool HasEditor => Editor is not null;

    partial void OnSearchTextChanged(string value) => Refresh();

    partial void OnSelectedChanged(LearnUnit? value)
    {
        if (value is not null && !_restoringSelection)
        {
            Editor = CreateEditor(value);
        }
    }

    [RelayCommand]
    private void Add()
    {
        Selected = null;
        Editor = CreateEditor(null);
    }

    /// <summary>
    /// Closes the editor and the selection. The narrow layout shows one pane at a time, so this is
    /// its way back to the list - from a word that was picked and from a new one alike.
    /// </summary>
    [RelayCommand]
    private void CloseEditor()
    {
        Selected = null;
        Editor = null;
    }

    public void Refresh()
    {
        var selected = Selected;
        var units = _context.Library.Words.Where(u => u.Kind == Kind);
        var search = SearchText.Trim();
        Items.Clear();
        foreach (var unit in units
                     .Where(u => search.Length == 0
                                 || u.BaseValue.Contains(search, StringComparison.OrdinalIgnoreCase)
                                 || u.Translation.Contains(search, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(u => u.BaseValue, StringComparer.CurrentCultureIgnoreCase))
        {
            Items.Add(unit);
        }
        OnPropertyChanged(nameof(CountText));
        // Clearing the list resets the selection; restore it without recreating the editor.
        // A selection hidden by the search is cleared, but its editor stays open.
        _restoringSelection = true;
        Selected = selected is not null && Items.Contains(selected) ? selected : null;
        _restoringSelection = false;
        Editor?.RefreshChoices();
    }

    private WordEditorViewModel CreateEditor(LearnUnit? unit) => Kind switch
    {
        WordKind.Noun => new NounEditorViewModel(_context, unit as Noun, _callbacks),
        WordKind.Adjective => new AdjectiveEditorViewModel(_context, unit as Adjective, _callbacks),
        WordKind.Preposition => new PrepositionEditorViewModel(_context, unit as Preposition, _callbacks),
        _ => new VerbEditorViewModel(_context, unit as Verb, _callbacks)
    };

    private void OnSaved(LearnUnit unit)
    {
        Refresh();
        Selected = null;
        Selected = unit;
    }

    private void OnDeleted()
    {
        Selected = null;
        Editor = null;
        Refresh();
    }

    private void OnCancelled() => Editor = Selected is null ? null : CreateEditor(Selected);
}

/// <summary>Adds, renames and deletes topics and assigns words to them.</summary>
public partial class TopicsViewModel : ObservableObject
{
    private readonly LibraryContext _context;

    public TopicsViewModel(LibraryContext context)
    {
        _context = context;
        Refresh();
    }

    public ObservableCollection<string> Topics { get; } = [];
    public ObservableCollection<ToggleOption<LearnUnit>> Words { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private string? _selectedTopic;

    [ObservableProperty]
    private string _newTopicName = string.Empty;

    [ObservableProperty]
    private string _renameText = string.Empty;

    [ObservableProperty]
    private string? _topicError;

    [ObservableProperty]
    private bool _isConfirmingDelete;

    public bool HasSelection => SelectedTopic is not null;
    public string DeleteLabel => IsConfirmingDelete ? "Confirm delete" : "Delete topic";

    partial void OnIsConfirmingDeleteChanged(bool value) => OnPropertyChanged(nameof(DeleteLabel));
    partial void OnNewTopicNameChanged(string value) => TopicError = null;
    partial void OnRenameTextChanged(string value) => TopicError = null;

    partial void OnSelectedTopicChanged(string? value)
    {
        RenameText = value ?? string.Empty;
        IsConfirmingDelete = false;
        TopicError = null;
        FillWords();
    }

    /// <summary>
    /// Brings the list up to date. An unchanged topic list and word chips are updated in place, so the
    /// selection, a name typed into the rename box and the focused chip survive a refresh.
    /// </summary>
    public void Refresh()
    {
        var topics = _context.Library.Topics.Order().ToList();
        if (!Topics.SequenceEqual(topics))
        {
            var selected = SelectedTopic;
            Topics.Clear();
            foreach (var topic in topics)
            {
                Topics.Add(topic);
            }
            // Clearing the list resets the selection in the view; restore it.
            SelectedTopic = selected is not null && Topics.Contains(selected) ? selected : null;
        }
        FillWords();
    }

    /// <summary>The narrow layout shows one pane at a time; this is its way back to the list.</summary>
    [RelayCommand]
    private void CloseDetail() => SelectedTopic = null;

    [RelayCommand]
    private Task AddTopic() => Modify(() =>
    {
        _context.Library.AddTopic(NewTopicName);
        var added = NewTopicName.Trim();
        NewTopicName = string.Empty;
        return added;
    });

    [RelayCommand]
    private Task RenameTopic() => SelectedTopic is null
        ? Task.CompletedTask
        : Modify(() =>
        {
            _context.RenameTopic(SelectedTopic, RenameText);
            return RenameText.Trim();
        });

    [RelayCommand]
    private async Task DeleteTopic()
    {
        if (SelectedTopic is null)
        {
            return;
        }
        if (!IsConfirmingDelete)
        {
            IsConfirmingDelete = true;
            return;
        }
        _context.Library.RemoveTopic(SelectedTopic);
        SelectedTopic = null;
        Refresh();
        await _context.SaveAsync();
    }

    /// <summary>Called by a word chip after it was toggled.</summary>
    [RelayCommand]
    private async Task ToggleWord(ToggleOption<LearnUnit> option)
    {
        if (SelectedTopic is null)
        {
            return;
        }
        _context.Library.SetTopicMembership(SelectedTopic, option.Value, option.IsSelected);
        await _context.SaveAsync();
    }

    private async Task Modify(Func<string> change)
    {
        string topic;
        try
        {
            topic = change();
        }
        catch (LibraryValidationException e)
        {
            TopicError = e.Errors[0].Message;
            return;
        }
        Refresh();
        SelectedTopic = topic;
        await _context.SaveAsync();
    }

    private void FillWords()
    {
        if (SelectedTopic is null)
        {
            Words.Clear();
            return;
        }

        var units = _context.Library.Words.OrderBy(u => u.BaseValue, StringComparer.CurrentCultureIgnoreCase).ToList();
        var sameWords = Words.Select(w => (w.Value, w.Label)).SequenceEqual(units.Select(u => (u, Label(u))));
        if (sameWords)
        {
            foreach (var word in Words)
            {
                word.IsSelected = word.Value.HasTopic(SelectedTopic);
            }
            return;
        }

        Words.Clear();
        foreach (var unit in units)
        {
            Words.Add(new ToggleOption<LearnUnit>(unit, Label(unit), unit.HasTopic(SelectedTopic)));
        }
    }

    private static string Label(LearnUnit unit) => $"{unit.BaseValue} · {DisplayNames.Singular(unit.Kind)}";
}
