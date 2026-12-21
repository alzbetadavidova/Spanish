using System.Text.Json;
using System.Text.Json.Serialization;
using Spanish.Core;

namespace Spanish.Tests;

public class JsonFileStoreTests
{
    private string _directory = null!;
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 9, 21, 14, 30, 5) };

    [SetUp]
    public void Setup()
    {
        _directory = Path.Combine(Path.GetTempPath(), "spanish-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_directory, recursive: true);
    }

    private JsonFileStore<LearnLibrary> Store(string file = "library.json", string? seed = null) =>
        new(Path.Combine(_directory, file), Seed(seed), () => new LearnLibrary { Topics = ["empty"] }, _clock);

    /// <summary>
    /// Mirrors how the app opens its packaged seed: a stream, or null when there is nothing to seed from.
    /// </summary>
    private static Func<Stream?>? Seed(string? path) =>
        path is null ? null : () => File.Exists(path) ? File.OpenRead(path) : null;

    [Test]
    public async Task Load_MissingFileWithoutSeed_CreatesEmpty()
    {
        var result = await Store().LoadAsync();

        Assert.That(result.Value.Topics, Is.EqualTo(new[] { "empty" }));
        Assert.That(result.CorruptFileBackupPath, Is.Null);
    }

    [Test]
    public async Task Load_MissingFileWithMissingSeed_CreatesEmpty()
    {
        var result = await Store(seed: Path.Combine(_directory, "nope.json")).LoadAsync();

        Assert.That(result.Value.Topics, Is.EqualTo(new[] { "empty" }));
    }

    [Test]
    public async Task Load_MissingFile_UsesSeed()
    {
        var seed = Path.Combine(_directory, "seed.json");
        await Store("seed.json").SaveAsync(TestData.Library());

        var result = await Store(seed: seed).LoadAsync();

        Assert.That(result.Value.Words.Count(), Is.EqualTo(3));
    }

    [TestCase(0, "kind; nice")]
    [TestCase(LearnLibrary.CurrentTranslationsVersion, "kind")]
    public async Task Load_ExistingFile_IsUpgradedFromTheSeedOnlyWhenOutOfDate(int version, string expected)
    {
        static LearnLibrary Amable(string translation, int version) => new()
        {
            TranslationsVersion = version,
            Adjectives = [new Adjective { BaseValue = "amable", Translation = translation }]
        };
        await Store("seed.json").SaveAsync(Amable("kind; nice", LearnLibrary.CurrentTranslationsVersion));
        await Store().SaveAsync(Amable("kind", version));
        var store = new JsonFileStore<LearnLibrary>(Path.Combine(_directory, "library.json"),
            Seed(Path.Combine(_directory, "seed.json")), () => new LearnLibrary(), _clock,
            new SeedUpgrade<LearnLibrary>(l => l.TranslationsVersion < LearnLibrary.CurrentTranslationsVersion,
                (l, starter) => l.AddMissingTranslations(starter)));

        var result = await store.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Adjectives[0].Translation, Is.EqualTo(expected));
            Assert.That(result.Value.TranslationsVersion, Is.EqualTo(LearnLibrary.CurrentTranslationsVersion));
        });
    }

    // The apk's asset streams are handed to the store, so it has to close them rather than leak one per load.
    [Test]
    public async Task Load_MissingFile_DisposesSeedStream()
    {
        var seed = new MemoryStream("""{ "Topics": ["seeded"] }"""u8.ToArray());
        var store = new JsonFileStore<LearnLibrary>(
            Path.Combine(_directory, "library.json"), () => seed, () => new LearnLibrary(), _clock);

        var result = await store.LoadAsync();

        Assert.That(result.Value.Topics, Is.EqualTo(new[] { "seeded" }));
        Assert.That(() => seed.Position, Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public async Task SaveThenLoad_RoundTripsLibraryWithProgress()
    {
        var library = TestData.Library();
        library.Nouns[0].RecordAnswer(ScenarioType.Gender, true, _clock.Now);
        var store = Store("nested/dir/library.json");

        await store.SaveAsync(library);
        var loaded = (await store.LoadAsync()).Value;

        Assert.Multiple(() =>
        {
            Assert.That(JsonSerializer.Serialize(loaded, JsonFileStore<LearnLibrary>.Options),
                Is.EqualTo(JsonSerializer.Serialize(library, JsonFileStore<LearnLibrary>.Options)));
            Assert.That(loaded.Nouns[0].GetProgress(ScenarioType.Gender)!.Index, Is.EqualTo(1));
            Assert.That(File.Exists(store.Path + ".tmp"), Is.False);
        });
    }

    [Test]
    public async Task Save_ShorterContent_ReplacesWholeFile()
    {
        var store = Store();
        await store.SaveAsync(TestData.Library());

        await store.SaveAsync(new LearnLibrary());

        Assert.That(() => JsonDocument.Parse(File.ReadAllText(store.Path)), Throws.Nothing);
        Assert.That((await store.LoadAsync()).Value.Words, Is.Empty);
    }

    [Test]
    public async Task Save_OmitsComputedUnitProperties()
    {
        var library = TestData.Library();
        library.Adjectives.Add(TestData.Bajo());
        library.Prepositions.Add(TestData.De());
        TestData.NumeralOf(NumeralCategory.Times, library).RecordAnswer(ScenarioType.NumberToText, true, _clock.Now);
        var store = Store();

        await store.SaveAsync(library);

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(store.Path));
        Assert.That(PropertyNames(json.RootElement), Has.None.EqualTo(nameof(LearnUnit.Kind))
            .And.None.EqualTo(nameof(LearnUnit.SupportedScenarios))
            .And.Some.EqualTo(nameof(LearnUnit.BaseValue)));
    }

    // Future unit types are covered without having to remember [JsonIgnore] on their overrides.
    private static IEnumerable<Type> UnitTypes() =>
        typeof(LearnUnit).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(LearnUnit)) && !t.IsAbstract)
            .Append(typeof(UnknownUnit));

    [TestCaseSource(nameof(UnitTypes))]
    public void Options_IgnoreOverridesOfIgnoredUnitProperties(Type unitType)
    {
        var names = JsonFileStore<LearnLibrary>.Options.GetTypeInfo(unitType).Properties.Select(p => p.Name);

        Assert.That(names, Has.None.EqualTo(nameof(LearnUnit.Kind))
            .And.None.EqualTo(nameof(LearnUnit.SupportedScenarios))
            .And.Some.EqualTo(nameof(LearnUnit.Progress)));
    }

    [Test]
    public async Task Load_FileWithComputedUnitProperties_LoadsAndDropsThemOnSave()
    {
        var store = Store();
        // Written by older versions; the values can be stale (Removed is no scenario type) or hand-edited.
        await File.WriteAllTextAsync(store.Path, """
            {
              "Nouns": [ { "Kind": "Noun", "SupportedScenarios": [ "Card", "Gender" ], "BaseValue": "perro", "Gender": "Masculine" } ],
              "Verbs": [ { "Kind": "Noun", "SupportedScenarios": [ "Removed" ], "BaseValue": "hablar", "NonPersonalGerund": "hablando" } ],
              "Adjectives": [ { "Kind": "Adjective", "SupportedScenarios": null, "BaseValue": "bajo", "FeminineValue": "baja" } ],
              "Prepositions": [ { "Kind": "Preposition", "SupportedScenarios": [], "BaseValue": "de", "Translation": "of" } ]
            }
            """);

        var result = await store.LoadAsync();
        var library = result.Value;
        await store.SaveAsync(library);

        Assert.Multiple(() =>
        {
            Assert.That(result.CorruptFileBackupPath, Is.Null);
            Assert.That(library.Nouns.Single().Gender, Is.EqualTo(Gender.Masculine));
            Assert.That(library.Verbs.Single().NonPersonalGerund, Is.EqualTo("hablando"));
            Assert.That(library.Adjectives.Single().FeminineValue, Is.EqualTo("baja"));
            Assert.That(library.Prepositions.Single().Translation, Is.EqualTo("of"));
            Assert.That(File.ReadAllText(store.Path), Does.Not.Contain("\"Kind\"").And.Not.Contain("\"SupportedScenarios\""));
        });
    }

    [Test]
    public void Options_StillApplyOtherIgnoreConditions()
    {
        var options = JsonFileStore<ConditionallyIgnored>.Options;

        Assert.Multiple(() =>
        {
            Assert.That(JsonSerializer.Serialize(new ConditionallyIgnored { Note = "kept" }, options), Does.Contain("\"Note\": \"kept\""));
            Assert.That(JsonSerializer.Serialize(new ConditionallyIgnored(), options), Does.Not.Contain("Note"));
        });
    }

    [Test]
    public void Save_Null_Throws()
    {
        Assert.That(() => Store().SaveAsync(null!), Throws.ArgumentNullException);
    }

    [Test]
    public async Task Load_CorruptFile_BacksUpAndFallsBack()
    {
        var store = Store();
        await File.WriteAllTextAsync(store.Path, "{ not json");

        var result = await store.LoadAsync();

        var expectedBackup = store.Path + ".bak-20260921-143005";
        Assert.Multiple(() =>
        {
            Assert.That(result.CorruptFileBackupPath, Is.EqualTo(expectedBackup));
            Assert.That(File.Exists(expectedBackup), Is.True);
            Assert.That(File.Exists(store.Path), Is.False);
            Assert.That(result.Value.Topics, Is.EqualTo(new[] { "empty" }));
        });
    }

    [Test]
    public async Task Load_CorruptFileWithSeed_BacksUpAndLoadsSeed()
    {
        var seed = Path.Combine(_directory, "seed.json");
        await Store("seed.json").SaveAsync(TestData.Library());
        var store = Store(seed: seed);
        await File.WriteAllTextAsync(store.Path, "{ not json");

        var result = await store.LoadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.CorruptFileBackupPath, Is.Not.Null);
            Assert.That(File.Exists(result.CorruptFileBackupPath), Is.True);
            Assert.That(result.Value.Words.Count(), Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Load_NullJson_TreatedAsCorrupt()
    {
        var store = Store();
        await File.WriteAllTextAsync(store.Path, "null");

        var result = await store.LoadAsync();

        var expectedBackup = store.Path + ".bak-20260921-143005";
        Assert.Multiple(() =>
        {
            Assert.That(result.CorruptFileBackupPath, Is.EqualTo(expectedBackup));
            Assert.That(File.Exists(expectedBackup), Is.True);
            Assert.That(File.Exists(store.Path), Is.False);
            Assert.That(result.Value.Topics, Is.EqualTo(new[] { "empty" }));
        });
    }

    [Test]
    public async Task Load_NullValues_BecomeEmpty()
    {
        var store = Store();
        await File.WriteAllTextAsync(store.Path,
            """{ "Nouns": [ { "BaseValue": "mesa", "Translation": null, "Topics": null, "Progress": null } ], "Verbs": null, "Topics": null }""");

        var library = (await store.LoadAsync()).Value;

        Assert.Multiple(() =>
        {
            Assert.That(library.Verbs, Is.Empty);
            Assert.That(library.Topics, Is.Empty);
            Assert.That(library.Nouns[0].TranslationAlternatives, Is.Empty);
            Assert.That(library.Nouns[0].Topics, Is.Empty);
            Assert.That(LearnStats.Build(library), Has.Count.EqualTo(1 + library.Numerals.Count));
        });
    }

    [Test]
    public async Task Load_NullElements_AreRemoved()
    {
        var store = Store();
        await File.WriteAllTextAsync(store.Path, """
            {
              "Nouns": [ null, { "BaseValue": "mesa", "Topics": [ null, "home" ],
                                 "Progress": { "Card": null, "Fill": { "Recent": [ null ], "Attempts": 1 } } } ],
              "Verbs": [ null, { "BaseValue": "comer", "PresentConjugations": [ "como", null, "come", "comemos", "comen" ],
                                 "PreteriteConjugations": [ null ] } ],
              "Topics": [ null, "home" ]
            }
            """);

        var library = (await store.LoadAsync()).Value;

        var mesa = library.Nouns.Single();
        var comer = library.Verbs.Single();
        Assert.Multiple(() =>
        {
            Assert.That(comer.PresentConjugations, Is.EqualTo(new[] { "como", "", "come", "comemos", "comen" }));
            Assert.That(comer.PreteriteConjugations, Is.EqualTo(new[] { "" }));
            Assert.That(library.Topics, Is.EqualTo(new[] { "home" }));
            Assert.That(mesa.Topics, Is.EqualTo(new[] { "home" }));
            Assert.That(mesa.Progress.Keys, Is.EqualTo(new[] { ScenarioType.Fill }));
            Assert.That(mesa.OverallIndex, Is.Null);
        });
    }

    [Test]
    public async Task Load_LegacyFile_IgnoresOldFieldsAndReadsGender()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "test.json");
        var store = new JsonFileStore<LearnLibrary>(path, null, () => new LearnLibrary(), _clock);

        var noun = (await store.LoadAsync()).Value.Nouns.Single();

        Assert.Multiple(() =>
        {
            Assert.That(noun.BaseValue, Is.EqualTo("ciudad"));
            Assert.That(noun.Gender, Is.EqualTo(Gender.Feminine));
            Assert.That(noun.PluralValue, Is.EqualTo("ciudades"));
            Assert.That(noun.Progress, Is.Empty);
        });
    }

    [Test]
    public async Task SaveThenLoad_SessionSettings_RoundTrips()
    {
        var store = new JsonFileStore<SessionSettings>(Path.Combine(_directory, "settings.json"), null, () => new SessionSettings(), _clock);
        var settings = new SessionSettings
        {
            IncludeVerbs = false,
            IncludeNumerals = false,
            NounScenarioTypes = [ScenarioType.Plural],
            NumeralScenarioTypes = [ScenarioType.TextToNumber],
            Topics = ["city"],
            Order = SessionOrder.Random,
            NewWordsPerDay = 20,
            Direction = Direction.SpanishToEnglish
        };

        await store.SaveAsync(settings);
        var loaded = (await store.LoadAsync()).Value;

        Assert.Multiple(() =>
        {
            Assert.That(loaded.IncludeVerbs, Is.False);
            Assert.That(loaded.IncludeNumerals, Is.False);
            Assert.That(loaded.NounScenarioTypes, Is.EqualTo(new[] { ScenarioType.Plural }));
            Assert.That(loaded.NumeralScenarioTypes, Is.EqualTo(new[] { ScenarioType.TextToNumber }));
            Assert.That(loaded.Topics, Is.EqualTo(new[] { "city" }));
            Assert.That(loaded.Order, Is.EqualTo(SessionOrder.Random));
            Assert.That(loaded.NewWordsPerDay, Is.EqualTo(20));
            Assert.That(loaded.Direction, Is.EqualTo(Direction.SpanishToEnglish));
        });
    }

    [Test]
    public async Task SaveThenLoad_NoLimitOnNewWords_RoundTrips()
    {
        // Null is a value here, not an absence, so it has to survive the trip.
        var store = new JsonFileStore<SessionSettings>(Path.Combine(_directory, "nolimit.json"), null, () => new SessionSettings(), _clock);

        await store.SaveAsync(new SessionSettings { NewWordsPerDay = null });
        var loaded = (await store.LoadAsync()).Value;

        Assert.That(loaded.NewWordsPerDay, Is.Null);
    }

    [Test]
    public async Task SaveThenLoad_Progress_KeepsTheDueDate()
    {
        var store = new JsonFileStore<LearnLibrary>(Path.Combine(_directory, "due.json"), null, () => new LearnLibrary(), _clock);
        var library = new LearnLibrary { Nouns = [TestData.Ciudad()] };
        library.Nouns[0].RecordAnswer(ScenarioType.Gender, true, _clock.Now);

        await store.SaveAsync(library);
        var progress = (await store.LoadAsync()).Value.Nouns[0].Progress[ScenarioType.Gender];

        Assert.Multiple(() =>
        {
            Assert.That(progress.Strength, Is.EqualTo(1));
            Assert.That(progress.DueAt, Is.EqualTo(_clock.Now.AddDays(1)));
            Assert.That(progress.FirstSeen, Is.EqualTo(_clock.Now));
        });
    }

    [Test]
    public void Abstractions_SystemImplementationsWork()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new SystemClock().Now, Is.EqualTo(DateTime.Now).Within(TimeSpan.FromMinutes(1)));
            Assert.That(new SystemRandomSource().Next(3), Is.InRange(0, 2));
        });
    }

    /// <summary>The names of all properties in <paramref name="element"/>, at any depth.</summary>
    private static IEnumerable<string> PropertyNames(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => PropertyNames(p.Value).Prepend(p.Name)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(PropertyNames),
        _ => []
    };

    public class ConditionallyIgnored
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Note { get; set; }
    }
}
