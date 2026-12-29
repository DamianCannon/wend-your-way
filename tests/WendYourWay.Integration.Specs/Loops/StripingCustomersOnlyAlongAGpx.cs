using WendYourWay.Core.Scoring;
using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Loops;

/// <summary>
/// Customers-only stripes on a route drawn along its GPX (T212, #216; raised in T211, user: "yes"): an imported route's
/// line is its GPX between the stretches on the map, so its stripes are worked out on that line, over the way for
/// customers, not where they'd be on the map's own line. On Fixtures/pavements.osm: a Run imported from a little
/// off the map: east along the footway for customers (120), south down the footpath (121), on across open ground, west
/// along the far road (200), north up the footpath (102) and the street (101), and off the map again.
/// </summary>
[TestFixture]
[NonParallelizable]
public class StripingCustomersOnlyAlongAGpx
{
    private NpgsqlDataSource _dataSource = null!;
    private PlannedLoop _imported = null!;
    private PlannedLoop _turned = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("pavements.osm"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        await NetworkBuild.Build(_dataSource);
        var planner = new LoopPlanner(new PostgisNetworkSlices(_dataSource), new MapGeometry(_dataSource), ScoringWeights.Default, matching: new RouteMatching(_dataSource));
        // From 60 m north-west of the street's end, off the map: east along the footway for customers, south down the
        // footpath, on south across open ground to the far road, west along it, north up the footpath and the street, and
        // off the map again. Two runs, a gap between. A point every 20 m or so.
        LatLon[] corners = [new(51.4634, -0.3026), new(51.4630, -0.3020), new(51.4630, -0.2990), new(51.4600, -0.2990), new(51.4570, -0.2990), new(51.4570, -0.3020), new(51.4600, -0.3020), new(51.4630, -0.3020), new(51.4634, -0.3026)];
        var gpx = new List<LatLon>();
        for (var c = 1; c < corners.Length; c++)
        {
            var (a, b) = (corners[c - 1], corners[c]);
            var steps = Math.Max(1, (int)(a.MetresTo(b) / 20));
            for (var s = 0; s < steps; s++) gpx.Add(new LatLon(a.Latitude + ((b.Latitude - a.Latitude) * s / steps), a.Longitude + ((b.Longitude - a.Longitude) * s / steps)));
        }
        gpx.Add(corners[^1]);
        var offered = await planner.ImportAsync(gpx);
        _imported = offered[0];
        _turned = (await offered.OtherWayRoundAsync(_imported))!;
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    // Each point of a route's stripes: on the footway for customers, along the top, 51.4630.
    private static IEnumerable<LatLon> Striped(PlannedLoop route) =>
        route.CustomersOnly.SelectMany(s => route.Line.Skip(s.From).Take(s.To - s.From + 1));

    private static bool OnTheFootwayForCustomers(LatLon p) => Math.Abs(p.Latitude - 51.4630) < 0.00005 && p.Longitude is >= -0.30205 and <= -0.29895;

    [Test]
    public void An_imported_route_s_stripes_are_over_the_way_for_customers() =>
        Assert.That((Striped(_imported).Any(), Striped(_imported).All(OnTheFootwayForCustomers)), Is.EqualTo((true, true)));

    [Test]
    public void Its_stripes_run_the_length_of_the_way() =>
        Assert.That(Striped(_imported).Max(p => p.Longitude) - Striped(_imported).Min(p => p.Longitude), Is.GreaterThan(0.0029));

    [Test]
    public void It_crosses_a_gap() => Assert.That(_imported.Gaps, Is.Not.Empty);

    [Test]
    public void Turned_round_its_stripes_are_still_over_it() =>
        Assert.That((Striped(_turned).Any(), Striped(_turned).All(OnTheFootwayForCustomers)), Is.EqualTo((true, true)));
}
