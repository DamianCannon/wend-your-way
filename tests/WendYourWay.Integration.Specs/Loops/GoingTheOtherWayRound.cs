using WendYourWay.Core.Loops;
using WendYourWay.Core.Scoring;
using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Loops;

/// <summary>
/// The other way round (T211, #215; user: "I'd like to be able to reverse a route direction from the default when I
/// want to run the other way round"): a route shown, run the opposite way, everything worked out again for that way;
/// a route to a finish from its finish back to its start. On Fixtures/richmond-park.osm.gz: a Loop planned, a route to
/// a finish, a route imported with a stretch off the map at its start, and a Wend It! variation of that.
/// </summary>
[TestFixture]
[NonParallelizable]
public class GoingTheOtherWayRound
{
    private static readonly LatLon PembrokeLodge = new(51.4436, -0.2963);

    private NpgsqlDataSource _dataSource = null!;
    private IOfferedLoops _loops = null!;
    private PlannedLoop _back = null!;
    private IOfferedLoops _toAFinish = null!;
    private PlannedLoop _fromTheFinish = null!;
    private IOfferedLoops _withAGap = null!;
    private PlannedLoop _gapBack = null!;
    private IReadOnlyList<LatLon> _gpx = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("richmond-park.osm.gz"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        await NetworkBuild.Build(_dataSource);
        var planner = new LoopPlanner(new PostgisNetworkSlices(_dataSource), new MapGeometry(_dataSource), ScoringWeights.Default, matching: new RouteMatching(_dataSource));
        _loops = await planner.PlanAsync(PembrokeLodge, distanceKm: 8);
        _back = (await _loops.OtherWayRoundAsync(_loops[0]))!;
        var finish = _loops[0].Line.MaxBy(p => p.MetresTo(PembrokeLodge));
        _toAFinish = await planner.PlanPointToPointAsync(PembrokeLodge, finish);
        _fromTheFinish = (await _toAFinish.OtherWayRoundAsync(_toAFinish[0]))!;
        // Its start pushed 150 m west, easing back over its first twentieth: a stretch off the map at the start, a gap.
        var line = _loops[0].Line;
        var n = line.Count / 20;
        _gpx = [new LatLon(line[0].Latitude, line[0].Longitude - 0.0022),
            .. line.Select((p, i) => i < n ? new LatLon(p.Latitude, p.Longitude - (0.0022 * (n - i) / n)) : p),
            new LatLon(line[0].Latitude, line[0].Longitude - 0.0022)];
        _withAGap = await planner.ImportAsync(_gpx);
        _gapBack = (await _withAGap.OtherWayRoundAsync(_withAGap[0]))!;
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    // How far along a line a point is, as a share of its points.
    private static LatLon At(IReadOnlyList<LatLon> line, double share) => line[(int)Math.Round(share * (line.Count - 1))];

    [Test]
    public void A_Loop_runs_the_same_line_the_other_way() =>
        Assert.That(_back.Line, Is.EqualTo(_loops[0].Line.Reverse()));

    [Test]
    public void It_s_as_long_with_the_same_ground() =>
        Assert.That((_back.Breakdown.LengthM, _back.Breakdown.OffRoadShare), Is.EqualTo((_loops[0].Breakdown.LengthM, _loops[0].Breakdown.OffRoadShare))
            .Using<(double, double)>((a, b) => Math.Abs(a.Item1 - b.Item1) < 0.001 && Math.Abs(a.Item2 - b.Item2) < 1e-9));

    [Test]
    public void Its_stops_come_in_the_other_order() =>
        Assert.That(_back.Anchors, Is.EqualTo(_loops[0].Anchors.Reverse()));

    [Test]
    public void Saved_it_s_made_of_its_Segments_the_other_way() =>
        Assert.That(_loops.TraversalsOf(_back), Is.EqualTo(_loops.TraversalsOf(_loops[0])!.Reverse().Select(t => (t.Key, !t.Forward))));

    [Test]
    public async Task Turned_round_again_it_s_the_Loop_it_was() =>
        Assert.That(await _loops.OtherWayRoundAsync(_back), Is.SameAs(_loops[0]));

    [Test]
    public async Task Nudged_it_still_runs_the_new_way()
    {
        var nudged = (await _loops.NudgeAsync(_back, new RemoveStopNudge(0), Leans.Centre))!.Loop;
        Assert.That(At(nudged.Line, 0.02).MetresTo(At(_loops[0].Line, 0.98)), Is.LessThan(150));
    }

    [Test]
    public void A_route_to_a_finish_starts_at_the_finish_and_ends_at_the_start() =>
        Assert.That((_fromTheFinish.Line[0], _fromTheFinish.Line[^1]), Is.EqualTo((_toAFinish[0].Line[^1], _toAFinish[0].Line[0])));

    //  An imported route is drawn along its own points off the map: the other way, from the GPX's end, its gaps too.
    [Test]
    public void An_imported_route_starts_where_its_GPX_ends() =>
        Assert.That((_gapBack.Line[0], _gapBack.Line[^1]), Is.EqualTo((_gpx[^1], _gpx[0])));

    [Test]
    public void Its_gaps_run_the_other_way_too() =>
        Assert.That(_gapBack.Gaps.Select(g => g.Line), Is.EqualTo(_withAGap[0].Gaps.Reverse().Select(g => g.Line.Reverse())));

    [Test]
    public void Its_GPX_s_stretch_off_the_map_is_at_its_end() =>
        Assert.That(At(_gapBack.Line, 0.99).MetresTo(At(_gpx, 0.01)), Is.LessThan(100));

    [Test]
    public async Task Nudged_an_imported_route_still_runs_along_its_GPX_the_new_way()
    {
        var nudged = (await _withAGap.NudgeAsync(_gapBack, new AvoidNudge(At(_gapBack.Line, 0.5)), Leans.Centre))!.Loop;
        Assert.That((nudged.Gaps.Select(g => g.Line), At(nudged.Line, 0.99).MetresTo(At(_gpx, 0.01)) < 100),
            Is.EqualTo((_gapBack.Gaps.Select(g => g.Line), true)));
    }

    //  A Wend It! variation is on the map all the way (T201): the other way round, still none of the route's gaps.
    [Test]
    public async Task A_Wend_It_variation_turned_round_has_none_of_the_route_s_gaps()
    {
        var wended = await _withAGap.WendItAsync(_withAGap[0]);
        Assume.That(wended, Is.Not.Null.And.Not.Empty);
        var back = await wended!.OtherWayRoundAsync(wended[0]);
        Assert.That((back is not null, back?.Gaps.Count, back?.Wended), Is.EqualTo((true, 0, wended[0].Wended)));
    }
}
