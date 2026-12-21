using Spanish.Core;
using Spanish.ViewModels;

namespace Spanish.Tests.ViewModels;

public class MainWindowSuggestionRequestTests
{
    private SuggestionRequests _requests = null!;

    // Fresh per test: NUnit shares one fixture instance, and a view model left from an earlier test
    // would still be listening and take the request first.
    [SetUp]
    public void Setup() => _requests = new SuggestionRequests();

    private MainWindowViewModel Create() =>
        new(new InMemoryStore<LearnLibrary>(TestData.Library()), new InMemoryStore<SessionSettings>(new SessionSettings()),
            new InMemoryStore<AppPreferences>(new AppPreferences()), new FakeThemeHost(), new FakeReminderScheduler(),
            _requests, new FakeRandom(), new FakeClock());

    private static LearnViewModel Learn(MainWindowViewModel vm) => (LearnViewModel)vm.NavItems[0].Page;

    [Test]
    public async Task ARequestThatArrivedWhileLoading_OpensTheSuggestionsOnceLoaded()
    {
        var vm = Create();
        _requests.Request();

        await vm.InitializeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Learn(vm).IsSuggestionsOpen, Is.True);
            Assert.That(_requests.IsPending, Is.False);
        });
    }

    [Test]
    public async Task NoRequest_LeavesTheSuggestionsClosed()
    {
        var vm = Create();

        await vm.InitializeAsync();

        Assert.That(Learn(vm).IsSuggestionsOpen, Is.False);
    }

    [Test]
    public async Task InitializingTwice_KeepsTheSamePagesAndOneListener()
    {
        var vm = Create();
        await vm.InitializeAsync();
        var learn = Learn(vm);

        await vm.InitializeAsync();
        _requests.Request();

        Assert.Multiple(() =>
        {
            Assert.That(Learn(vm), Is.SameAs(learn), "a second attach on Android must not reload the library");
            Assert.That(learn.IsSuggestionsOpen, Is.True);
            Assert.That(_requests.IsPending, Is.False);
        });
    }

    [Test]
    public async Task ARequestWhileRunning_GoesToLearnAndOpensTheSuggestions()
    {
        var vm = Create();
        await vm.InitializeAsync();
        vm.SelectedNav = vm.NavItems[2];

        _requests.Request();

        Assert.Multiple(() =>
        {
            Assert.That(vm.SelectedNav, Is.SameAs(vm.NavItems[0]));
            Assert.That(Learn(vm).IsSuggestionsOpen, Is.True);
            Assert.That(_requests.IsPending, Is.False);
        });
    }
}
