using WendYourWay.Core.Loops;
using WendYourWay.Core.Scoring;
using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Loops;

/// <summary>
/// Wend It! (T194, #198; STORY-052): a route imported, found again through its turning points, its variations with less
/// road offered alone, each saying what it gains, and each nudgeable and savable as a Loop offered is. On
/// Fixtures/richmond-park.osm.gz, the route a Loop of Wend Your Way's own leaning to tarmac, as a GPX carries it.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WendingARoute
{
    private static readonly LatLon PembrokeLodge = new(51.4436, -0.2963);

    private NpgsqlDataSource _dataSource = null!;
    private IOfferedLoops _imported = null!;
    private IOfferedLoops _wended = null!;
    private IOfferedLoops _withAGap = null!;
    private IOfferedLoops? _wendedWithAGap;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("richmond-park.osm.gz"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        await NetworkBuild.Build(_dataSource);
        var planner = new LoopPlanner(new PostgisNetworkSlices(_dataSource), new MapGeometry(_dataSource), ScoringWeights.Default, matching: new RouteMatching(_dataSource));
        var tarmac = (await planner.PlanAsync(PembrokeLodge, distanceKm: 8, new Leans(0, -1)))[0];
        _imported = await planner.ImportAsync(tarmac.Line);
        _wended = (await _imported.WendItAsync(_imported[0]))!;
        // Its start pushed 150 m west, easing back over its first twentieth: a stretch off the map at the start, a gap.
        var n = tarmac.Line.Count / 20;
        _withAGap = await planner.ImportAsync([new LatLon(tarmac.Line[0].Latitude, tarmac.Line[0].Longitude - 0.0022),
            .. tarmac.Line.Select((p, i) => i < n ? new LatLon(p.Latitude, p.Longitude - (0.0022 * (n - i) / n)) : p),
            new LatLon(tarmac.Line[0].Latitude, tarmac.Line[0].Longitude - 0.0022)]);
        _wendedWithAGap = await _withAGap.WendItAsync(_withAGap[0]);
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    //  T201 (user: "an original part of the route that was not on the map was left showing when I wended the route while I'd
    //  expect it to be cleared and to show again only if I undo"): a variation is on the map all the way; the route's gaps
    //  stay with the route.
    [Test]
    public void A_variation_has_none_of_the_route_s_gaps() =>
        Assert.That((_withAGap[0].Gaps.Count > 0, _wendedWithAGap?.Count > 0, _wendedWithAGap?.All(v => v.Gaps.Count == 0)), Is.EqualTo((true, true, true)));

    //  Found (user: "then remove a stop ... so that I can nudge the route - as soon as I remove a stop the dots come back"): a
    //  nudged variation is still the planner's own, on the map all the way, not along the route's GPX.
    [Test]
    public async Task Nudged_a_variation_still_has_none()
    {
        var variation = _wendedWithAGap!.First(v => v.Anchors.Count > 0);
        var nudged = await _wendedWithAGap!.NudgeAsync(variation, new RemoveStopNudge(0), Leans.Centre);
        Assert.That((nudged is not null, nudged?.Loop.Gaps.Count), Is.EqualTo((true, 0)));
    }

    //  And nudged again, still none.
    [Test]
    public async Task Nudged_twice_still_none()
    {
        var variation = _wendedWithAGap!.First(v => v.Anchors.Count > 1);
        var once = (await _wendedWithAGap!.NudgeAsync(variation, new RemoveStopNudge(0), Leans.Centre))!.Loop;
        var twice = await _wendedWithAGap!.NudgeAsync(once, new RemoveStopNudge(0), Leans.Centre);
        Assert.That((twice is not null, twice?.Loop.Gaps.Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void It_offers_variations_with_less_road() =>
        Assert.That(_wended.Select(v => v.Wended?.RoadSavedM), Is.Not.Empty.And.All.GreaterThan(0));

    [Test]
    public void The_most_road_saved_comes_first() =>
        Assert.That(_wended.Select(v => v.Wended!.RoadSavedM), Is.Ordered.Descending);

    [Test]
    public void Each_keeps_half_or_more_of_the_route() =>
        Assert.That(_wended.Select(v => v.Wended!.KeptShare), Is.All.InRange(WendIt.KeptAtLeast, 1));

    [Test]
    public void Each_can_be_saved_by_its_Segments() =>
        Assert.That(_wended.Select(v => _wended.TraversalsOf(v)), Is.All.Not.Null);

    [Test]
    public async Task Each_can_be_nudged() =>
        Assert.That(await _wended.NudgeAsync(_wended[0], new AvoidNudge(_wended[0].Line[_wended[0].Line.Count / 2]), Leans.Centre), Is.Not.Null);

    //  No two the same run again: each shares no more than 90% of its ground with another (found: five, each saving 83 m).
    [Test]
    public void No_two_are_alike()
    {
        var grounds = _wended.Select(v => _wended.TraversalsOf(v)!.Select(t => t.Key).ToHashSet()).ToArray();
        var alike = from a in Enumerable.Range(0, grounds.Length) from b in Enumerable.Range(0, grounds.Length)
                    where a < b && grounds[a].Intersect(grounds[b]).Count() > WendIt.MostAlike * Math.Min(grounds[a].Count, grounds[b].Count)
                    select (a, b);
        Assert.That(alike, Is.Empty);
    }

    //  A route Wend Your Way doesn't know: none.
    [Test]
    public async Task A_route_not_offered_here_has_none() =>
        Assert.That(await _wended.WendItAsync(_imported[0] with { }), Is.Null);
}
