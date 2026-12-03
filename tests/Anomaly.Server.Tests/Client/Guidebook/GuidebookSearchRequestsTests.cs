using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>The palette's searches off the main thread (<see cref="GuidebookSearchRequests"/>): stale results dropped, Enter while busy, a cancel.</summary>
public class GuidebookSearchRequestsTests
{
    [Fact]
    public void Enter_while_busy_opens_the_first_result_when_it_arrives()
    {
        var requests = new GuidebookSearchRequests();
        int plasma = requests.TextChanged(keepOpen: false);
        requests.Enter();
        Assert.Equal((true, false), requests.Finished(plasma, stillBusy: true, paletteOpen: true)); // a newer search is on its way: shown only
        Assert.True(requests.OpenWhenReady);
        Assert.Equal((true, true), requests.Finished(plasma, stillBusy: false, paletteOpen: true));
        Assert.False(requests.OpenWhenReady); // opened once
    }

    [Fact]
    public void Enter_while_busy_then_esc_opens_nothing()
    {
        var requests = new GuidebookSearchRequests();
        int plasma = requests.TextChanged(keepOpen: false);
        requests.Enter();
        requests.Cancel(); // Esc, or the window closed
        Assert.Equal((false, false), requests.Finished(plasma, stillBusy: false, paletteOpen: false));
        Assert.Equal((false, false), requests.Finished(plasma, stillBusy: false, paletteOpen: true)); // the palette opened again: still dropped
        Assert.False(requests.OpenWhenReady);
    }

    [Fact]
    public void A_search_for_an_older_text_is_dropped()
    {
        var requests = new GuidebookSearchRequests();
        int plas = requests.TextChanged(keepOpen: false);
        requests.TextChanged(keepOpen: false); // "plasma" typed while "plas" was searched, before its own search started
        Assert.Equal((false, false), requests.Finished(plas, stillBusy: true, paletteOpen: true));
    }

    [Fact]
    public void A_key_typed_after_enter_shows_the_new_results_without_opening_them()
    {
        var requests = new GuidebookSearchRequests();
        requests.TextChanged(keepOpen: false);
        requests.Enter();
        int next = requests.TextChanged(keepOpen: false);
        Assert.Equal((true, false), requests.Finished(next, stillBusy: false, paletteOpen: true));
        // the guidebook finished loading while Enter waited: the search it starts keeps the wish to open
        requests.Enter();
        int loaded = requests.TextChanged(keepOpen: true);
        Assert.Equal((true, true), requests.Finished(loaded, stillBusy: false, paletteOpen: true));
    }
}
