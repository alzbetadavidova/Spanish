using Spanish.Core;

namespace Spanish.Tests;

public class LearnSessionTests
{
    private readonly FakeClock _clock = new();

    private LearnSession CreateSession(LearnLibrary library, SessionSettings settings, FakeRandom? random = null)
    {
        random ??= new FakeRandom();
        return new LearnSession(library, settings, new ScenarioFactory(random, library), random, _clock);
    }

    [Test]
    public void Constructor_NullArguments_Throw()
    {
        var library = new LearnLibrary();
        var settings = new SessionSettings();
        var factory = new ScenarioFactory(new FakeRandom(), library);
        var random = new FakeRandom();

        Assert.Multiple(() =>
        {
            Assert.That(() => new LearnSession(null!, settings, factory, random, _clock), Throws.ArgumentNullException);
            Assert.That(() => new LearnSession(library, null!, factory, random, _clock), Throws.ArgumentNullException);
            Assert.That(() => new LearnSession(library, settings, null!, random, _clock), Throws.ArgumentNullException);
            Assert.That(() => new LearnSession(library, settings, factory, null!, _clock), Throws.ArgumentNullException);
            Assert.That(() => new LearnSession(library, settings, factory, random, null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void GetExercises_DefaultSettings_PairsWordsWithPracticableScenarios()
    {
        var exercises = LearnSession.GetExercises(TestData.Library(), new SessionSettings());

        Assert.That(exercises.Select(e => $"{e.Unit.BaseValue}:{e.Type}"), Is.EqualTo(new[]
        {
            "ciudad:Card", "ciudad:Fill", "ciudad:Gender",
            "perro:Card", "perro:Fill", "perro:Gender",
            "hablar:Card", "hablar:Fill", "hablar:Present", "hablar:Preterite", "hablar:PresentEndings", "hablar:PreteriteEndings",
            "hablar:Imperfect", "hablar:ImperfectEndings",
            "números 0–20:NumberToText", "números 0–20:TextToNumber",
            "números 21–100:NumberToText", "números 21–100:TextToNumber",
            "números 101–999:NumberToText", "números 101–999:TextToNumber",
            "miles:NumberToText", "miles:TextToNumber",
            "millones:NumberToText", "millones:TextToNumber",
            "fechas:NumberToText", "fechas:TextToNumber",
            "horas:NumberToText", "horas:TextToNumber",
            "fechas y horas:NumberToText", "fechas y horas:TextToNumber"
        }));
    }

    [Test]
    public void GetExercises_NumeralsIgnoreTopicsAndFollowTheirScenarios()
    {
        var settings = new SessionSettings
        {
            IncludeNouns = false,
            IncludeVerbs = false,
            Topics = ["animals"],
            NumeralScenarioTypes = [ScenarioType.TextToNumber]
        };

        var exercises = LearnSession.GetExercises(TestData.Library(), settings);

        Assert.That(exercises.Select(e => $"{e.Unit.Kind}:{e.Type}"),
            Is.EqualTo(Enumerable.Repeat("Numeral:TextToNumber", Numeral.CreateBuiltIn().Count)));
    }

    [Test]
    public void Next_EmptyLibrary_OffersNumerals()
    {
        var scenario = (TypedScenario)CreateSession(new LearnLibrary(), new SessionSettings()).Next()!;

        // Nothing practiced yet, so the first exercise wins the tie: 0 to words.
        Assert.Multiple(() =>
        {
            Assert.That(((Numeral)scenario.Unit).Category, Is.EqualTo(NumeralCategory.Numbers0To20));
            Assert.That(scenario.Type, Is.EqualTo(ScenarioType.NumberToText));
            Assert.That(scenario.Prompt, Is.EqualTo("0"));
        });
    }

    [Test]
    public void GetExercises_FiltersKindTopicAndScenario()
    {
        var settings = new SessionSettings
        {
            IncludeNumerals = false,
            IncludeVerbs = false,
            NounScenarioTypes = [ScenarioType.Plural],
            Topics = ["animals"]
        };

        var exercises = LearnSession.GetExercises(TestData.Library(), settings);

        Assert.That(exercises, Is.EqualTo(new[] { new Exercise(exercises[0].Unit, ScenarioType.Plural) }));
        Assert.That(exercises[0].Unit.BaseValue, Is.EqualTo("perro"));
    }

    [Test]
    public void GetExercises_NullArguments_Throw()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => LearnSession.GetExercises(null!, new SessionSettings()), Throws.ArgumentNullException);
            Assert.That(() => LearnSession.GetExercises(new LearnLibrary(), null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void Next_NoMatchingExercises_ReturnsNull()
    {
        var session = CreateSession(new LearnLibrary(), new SessionSettings { IncludeNumerals = false });

        Assert.That(session.Next(), Is.Null);
    }

    [Test]
    public void Next_LeastLearned_PrefersNeverPracticedThenLowestIndex()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro()] };
        var settings = new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Gender] };
        library.Nouns[0].RecordAnswer(ScenarioType.Gender, false, _clock.Now);
        var session = CreateSession(library, settings);

        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("perro"));

        library.Nouns[1].RecordAnswer(ScenarioType.Gender, true, _clock.Now);
        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_LeastRecentlyPracticed_PrefersOldest()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro()] };
        var settings = new SessionSettings
        {
            IncludeNumerals = false,
            NounScenarioTypes = [ScenarioType.Gender],
            Order = SessionOrder.LeastRecentlyPracticed
        };
        library.Nouns[0].RecordAnswer(ScenarioType.Gender, false, _clock.Now);
        library.Nouns[1].RecordAnswer(ScenarioType.Gender, true, _clock.Now.AddDays(-3));

        var next = CreateSession(library, settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("perro"));
    }

    [Test]
    public void Next_LeastRecentlyPracticed_NeverPracticedComesFirst()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro(), new Noun { BaseValue = "mesa" }] };
        var settings = new SessionSettings
        {
            IncludeNumerals = false,
            NounScenarioTypes = [ScenarioType.Gender],
            Order = SessionOrder.LeastRecentlyPracticed
        };
        // All three are known from their cards, so none is a new word and none is due again yet.
        // That leaves the order setting to decide, which is what this is about.
        foreach (var noun in library.Nouns)
        {
            noun.RecordAnswer(ScenarioType.Card, true, _clock.Now);
        }
        library.Nouns[0].RecordAnswer(ScenarioType.Gender, true, _clock.Now);
        // perro has progress without answers and mesa has none at all; the two tie, and the random
        // source picks the second.
        library.Nouns[1].Progress[ScenarioType.Gender] = new LearnProgress();
        var random = new FakeRandom(1);

        var next = CreateSession(library, settings, random).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("mesa"));
        Assert.That(random.Requests[0], Is.EqualTo(2));
    }

    [Test]
    public void Next_Random_PicksAmongAllWithRandomSource()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro()] };
        var settings = new SessionSettings
        {
            IncludeNumerals = false,
            NounScenarioTypes = [ScenarioType.Gender],
            Order = SessionOrder.Random
        };
        library.Nouns[1].RecordAnswer(ScenarioType.Gender, true, _clock.Now);
        // First value picks the candidate, second decides singular/plural.
        var random = new FakeRandom(1, 0);

        var next = CreateSession(library, settings, random).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("perro"));
        Assert.That(random.Requests[0], Is.EqualTo(2));
    }

    [Test]
    public void Next_AvoidsRecentlyAnsweredExercises()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro()] };
        var settings = new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Gender], Order = SessionOrder.Random };
        var session = CreateSession(library, settings);

        var first = session.Next()!;
        session.Record(first, true);
        var second = session.Next()!;

        Assert.That(second.Unit, Is.Not.SameAs(first.Unit));
    }

    private static LearnLibrary GenderLibrary(int count) => new()
    {
        Nouns = Enumerable.Range(0, count).Select(i => new Noun { BaseValue = $"n{i}", Translation = "x" }).ToList()
    };

    private static readonly SessionSettings RandomGender = new()
    {
        IncludeNumerals = false,
        NounScenarioTypes = [ScenarioType.Gender],
        Order = SessionOrder.Random
    };

    [Test]
    public void Next_ThreeExercises_AvoidsBothRecentOnes()
    {
        var session = CreateSession(GenderLibrary(3), RandomGender);
        session.Record(session.Next()!, true); // n0
        session.Record(session.Next()!, true); // n1

        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("n2"));
    }

    [Test]
    public void Next_ManyExercises_AvoidsLastFiveThenAllowsOldestAgain()
    {
        var session = CreateSession(GenderLibrary(7), RandomGender);
        var answered = new List<string>();
        for (var i = 0; i < LearnSession.RecentCapacity; i++)
        {
            var scenario = session.Next()!;
            answered.Add(scenario.Unit.BaseValue);
            session.Record(scenario, true);
        }
        Assert.That(answered, Is.EqualTo(new[] { "n0", "n1", "n2", "n3", "n4" }));

        var sixth = session.Next()!;
        Assert.That(sixth.Unit.BaseValue, Is.EqualTo("n5"));

        session.Record(sixth, true);
        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("n0"));
    }

    [Test]
    public void Next_DuplicateWordsFromFile_DoesNotCrash()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Ciudad()] };
        var session = CreateSession(library, new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Gender] });

        session.Record(session.Next()!, true);

        Assert.That(session.Next(), Is.Not.Null);
    }

    [Test]
    public void Settings_ReplacedMidSession_KeepsCounters()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()], Verbs = [TestData.Hablar()] };
        var session = CreateSession(library, new SessionSettings { IncludeNumerals = false, IncludeVerbs = false, NounScenarioTypes = [ScenarioType.Gender] });
        session.Record(session.Next()!, true);

        session.Settings = new SessionSettings { IncludeNumerals = false, IncludeNouns = false, VerbScenarioTypes = [ScenarioType.Gerund] };

        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("hablar"));
        Assert.That(session.Answered, Is.EqualTo(1));
        Assert.That(() => session.Settings = null!, Throws.ArgumentNullException);
    }

    [Test]
    public void Next_SingleExercise_RepeatsIt()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()] };
        var settings = new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Gender] };
        var session = CreateSession(library, settings);

        session.Record(session.Next()!, true);

        Assert.That(session.Next()!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_UsesSettingsDirection()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()] };
        var settings = new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Card], Direction = Direction.SpanishToEnglish };

        var card = (CardScenario)CreateSession(library, settings).Next()!;

        Assert.That(card.Direction, Is.EqualTo(Direction.SpanishToEnglish));
    }

    [Test]
    public void Record_UpdatesProgressAndCounters()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()] };
        var session = CreateSession(library, new SessionSettings { IncludeNumerals = false, NounScenarioTypes = [ScenarioType.Gender] });
        var scenario = session.Next()!;

        session.Record(scenario, true);
        session.Record(scenario, false);

        Assert.Multiple(() =>
        {
            Assert.That(session.Answered, Is.EqualTo(2));
            Assert.That(session.CorrectCount, Is.EqualTo(1));
            Assert.That(library.Nouns[0].GetProgress(ScenarioType.Gender)!.Index, Is.EqualTo(0.5));
            Assert.That(library.Nouns[0].GetProgress(ScenarioType.Gender)!.LastPracticed, Is.EqualTo(_clock.Now));
        });
    }

    [Test]
    public void Record_Null_Throws()
    {
        Assert.That(() => CreateSession(new LearnLibrary(), new SessionSettings()).Record(null!, true),
            Throws.ArgumentNullException);
    }

    [Test]
    public void Exercise_Key_IgnoresCase()
    {
        var upper = new Noun { BaseValue = "Ciudad" };

        Assert.That(new Exercise(upper, ScenarioType.Card).Key, Is.EqualTo("Noun:ciudad:Card"));
    }

    // --- Due dates: a word is asked when it is about to be forgotten, not when it scores worst. ---

    private static readonly SessionSettings GenderOnly = new()
    {
        IncludeNumerals = false,
        NounScenarioTypes = [ScenarioType.Gender]
    };

    /// <summary>Answers <paramref name="noun"/>'s gender right <paramref name="times"/> times, all at <paramref name="at"/>.</summary>
    private static Noun Answered(Noun noun, DateTime at, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            noun.RecordAnswer(ScenarioType.Gender, true, at);
        }

        return noun;
    }

    [Test]
    public void Next_AWordThatIsDue_BeatsOneThatIsNotEvenWhenItScoresBetter()
    {
        // ciudad came due yesterday and has been right every time; perro was missed just now and so
        // scores worst of the two. Least learned first would have asked perro, which is the old
        // mistake: it was just seen, and asking it again now teaches nothing.
        var library = new LearnLibrary { Nouns = [Answered(TestData.Ciudad(), _clock.Now.AddDays(-2)), TestData.Perro()] };
        library.Nouns[1].RecordAnswer(ScenarioType.Gender, false, _clock.Now);

        var next = CreateSession(library, GenderOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_TwoWordsDue_AsksTheOneThatHasWaitedLongest()
    {
        var library = new LearnLibrary
        {
            Nouns = [Answered(TestData.Perro(), _clock.Now.AddDays(-3)), Answered(TestData.Ciudad(), _clock.Now.AddDays(-10))]
        };

        var next = CreateSession(library, GenderOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_AWordLongOverdue_BeatsOneNeverMet()
    {
        // The point of the change: a word about to be lost is worth more than a word not yet started.
        var library = new LearnLibrary
        {
            Nouns = [Answered(TestData.Ciudad(), _clock.Now.AddYears(-1)), new Noun { BaseValue = "mesa", Translation = "table" }]
        };

        var next = CreateSession(library, GenderOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_NothingDue_PrefersAWordNeverMetOverOneNotDueYet()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), new Noun { BaseValue = "mesa", Translation = "table" }] };
        // ciudad is known from its card and not due again, but its gender has never been asked, so
        // on the order key alone the two are equal. The word itself being new is what decides it.
        library.Nouns[0].RecordAnswer(ScenarioType.Card, true, _clock.Now);

        var next = CreateSession(library, GenderOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("mesa"));
    }

    [Test]
    public void Next_AWordAnsweredBeforeDueDatesWereKept_CountsAsDue()
    {
        var library = new LearnLibrary { Nouns = [TestData.Ciudad(), TestData.Perro()] };
        // What an older progress file holds: answers, but no due date to go with them.
        library.Nouns[0].Progress[ScenarioType.Gender] =
            new LearnProgress { Attempts = 1, Recent = [new AnswerRecord(_clock.Now, true)] };
        // perro was just missed, so it would win on score alone; being due has to beat that.
        library.Nouns[1].RecordAnswer(ScenarioType.Gender, false, _clock.Now);

        var next = CreateSession(library, GenderOnly).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_Random_IgnoresDueDatesEntirely()
    {
        var library = new LearnLibrary
        {
            // ciudad is a year overdue, so only Random would ever look past it.
            Nouns = [Answered(TestData.Ciudad(), _clock.Now.AddYears(-1)), new Noun { BaseValue = "mesa", Translation = "table" }]
        };
        var settings = GenderOnly with { Order = SessionOrder.Random };
        // First value picks the candidate, second decides singular/plural.
        var random = new FakeRandom(1, 0);

        var next = CreateSession(library, settings, random).Next();

        Assert.Multiple(() =>
        {
            Assert.That(next!.Unit.BaseValue, Is.EqualTo("mesa"));
            Assert.That(random.Requests[0], Is.EqualTo(2), "both words should have been candidates");
        });
    }

    // --- The day's ration of new words. ---

    /// <summary>A library with a word met yesterday and not due again, plus one never met.</summary>
    private LearnLibrary MetYesterdayAndNeverMet() => new()
    {
        Nouns = [Answered(TestData.Ciudad(), _clock.Now.AddDays(-1), 2), new Noun { BaseValue = "mesa", Translation = "table" }]
    };

    /// <summary>A library with a word met today and not due again, plus one never met.</summary>
    private LearnLibrary MetTodayAndNeverMet() => new()
    {
        Nouns = [Answered(TestData.Ciudad(), _clock.Now), new Noun { BaseValue = "mesa", Translation = "table" }]
    };

    [Test]
    public void Next_TheDaysNewWordsAreUsedUp_LeavesThemUntilNothingElseIsWaiting()
    {
        // ciudad was met today, which is the whole ration, so mesa has to wait for tomorrow.
        var settings = GenderOnly with { NewWordsPerDay = 1 };

        var next = CreateSession(MetTodayAndNeverMet(), settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_WordsMetOnAnEarlierDay_DoNotCountAgainstTodaysRation()
    {
        var settings = GenderOnly with { NewWordsPerDay = 1 };

        var next = CreateSession(MetYesterdayAndNeverMet(), settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("mesa"));
    }

    [Test]
    public void Next_NoLimitOnNewWords_KeepsOfferingThem()
    {
        // The same library as the test above, where one a day held mesa back.
        var settings = GenderOnly with { NewWordsPerDay = null };

        var next = CreateSession(MetTodayAndNeverMet(), settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("mesa"));
    }

    [Test]
    public void Next_AWordMetTodayOutsideTheseSettings_StillSpendsTheRation()
    {
        // The limit is on the day's learning, so switching topic must not buy another word.
        var library = MetYesterdayAndNeverMet();
        library.Verbs = [TestData.Hablar()];
        library.Verbs[0].RecordAnswer(ScenarioType.Card, true, _clock.Now);
        var settings = GenderOnly with { NewWordsPerDay = 1, IncludeVerbs = false };

        var next = CreateSession(library, settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }

    [Test]
    public void Next_TheRationIsSpentAndNothingElseExists_StillAsksTheNewWord()
    {
        // A session must always have something to show, so the limit defers rather than excludes.
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()] };
        var settings = GenderOnly with { NewWordsPerDay = 0 };

        var next = CreateSession(library, settings).Next();

        Assert.That(next!.Unit.BaseValue, Is.EqualTo("ciudad"));
    }
}

public class SessionSettingsTests
{
    [Test]
    public void Includes_ChecksKindAndTopics()
    {
        var nounsOnly = new SessionSettings { IncludeVerbs = false };
        var animals = new SessionSettings { Topics = ["ANIMALS"] };
        var nothing = new SessionSettings { IncludeNouns = false };

        Assert.Multiple(() =>
        {
            Assert.That(nounsOnly.Includes(TestData.Ciudad()), Is.True);
            Assert.That(nounsOnly.Includes(TestData.Hablar()), Is.False);
            Assert.That(animals.Includes(TestData.Perro()), Is.True);
            Assert.That(animals.Includes(TestData.Ciudad()), Is.False);
            Assert.That(nothing.Includes(TestData.Perro()), Is.False);
            Assert.That(() => nothing.Includes(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void ScenarioTypesFor_ReturnsListOfKind()
    {
        var settings = new SessionSettings();

        Assert.Multiple(() =>
        {
            Assert.That(settings.ScenarioTypesFor(WordKind.Noun), Is.EqualTo(SessionSettings.DefaultNounScenarioTypes));
            Assert.That(settings.ScenarioTypesFor(WordKind.Verb), Is.EqualTo(SessionSettings.DefaultVerbScenarioTypes));
        });
    }
}

public class LearnCacheTests
{
    [Test]
    public void Has_OnlyLooksAtRequestedDepth()
    {
        var cache = new LearnCache(3);
        cache.Add("a");
        cache.Add("b");

        Assert.Multiple(() =>
        {
            Assert.That(cache.Has("a", 2), Is.True);
            Assert.That(cache.Has("a", 1), Is.False);
            Assert.That(cache.Has("b", 1), Is.True);
            Assert.That(cache.Has("b", 0), Is.False);
            Assert.That(cache.Has("c", 5), Is.False);
        });
    }

    [Test]
    public void Add_OverCapacity_DropsOldest()
    {
        var cache = new LearnCache(2);
        cache.Add("a");
        cache.Add("b");
        cache.Add("c");

        Assert.That(cache.Has("a", 10), Is.False);
        Assert.That(cache.Has("b", 10), Is.True);
    }

    [Test]
    public void Constructor_NonPositiveCapacity_Throws()
    {
        Assert.That(() => new LearnCache(0), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Touch_MovesExistingKeyToFrontAndAddsNewOnes()
    {
        var cache = new LearnCache(3);
        cache.Add("a");
        cache.Add("b");
        cache.Add("c");

        cache.Touch("a"); // b, c, a
        cache.Touch("d"); // c, a, d

        Assert.Multiple(() =>
        {
            Assert.That(cache.Has("a", 2), Is.True);
            Assert.That(cache.Has("d", 1), Is.True);
            Assert.That(cache.Has("c", 3), Is.True);
            Assert.That(cache.Has("c", 2), Is.False);
            Assert.That(cache.Has("b", 3), Is.False);
        });
    }

    [Test]
    public void Touch_ExistingKeyWhileNotFull_MovesItToFront()
    {
        var cache = new LearnCache(3);
        cache.Add("a");
        cache.Add("b");

        cache.Touch("a"); // b, a

        Assert.Multiple(() =>
        {
            Assert.That(cache.Has("a", 1), Is.True);
            Assert.That(cache.Has("b", 1), Is.False);
            Assert.That(cache.Has("b", 2), Is.True);
        });
    }
}
