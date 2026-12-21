namespace Spanish.Tests;

public class SuggestionRequestsTests
{
    [Test]
    public void Request_IsKeptUntilTaken_AndTakenOnce()
    {
        var requests = new SuggestionRequests();
        var raised = 0;
        requests.Requested += (_, _) => raised++;

        requests.Request();

        Assert.Multiple(() =>
        {
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(requests.IsPending, Is.True);
            Assert.That(requests.Take(), Is.True);
            Assert.That(requests.Take(), Is.False);
            Assert.That(requests.IsPending, Is.False);
        });
    }

    [Test]
    public void Request_WithNobodyListening_StillWaits()
    {
        var requests = new SuggestionRequests();

        requests.Request();

        Assert.That(requests.IsPending, Is.True);
    }
}
