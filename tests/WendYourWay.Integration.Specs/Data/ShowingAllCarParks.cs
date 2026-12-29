using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Data;

/// <summary>
/// All car parks on the map (T208, #212; user: "the OSM map has lots of P symbols at a certain zoom level and our
/// Parking layer has far fewer"): the open-air car parks in a view, Trailheads or not, from the areas and points the
/// import keeps. On Fixtures/all-car-parks.osm, with no paths or green areas: a named car park drawn as an area
/// (way 300), an unnamed one as a point (400), and the customers-only, multi-storey, street-side, private and
/// far-away ones the layer leaves out.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ShowingAllCarParks
{
    private static readonly MapBounds AroundOakham = new(52.66, -0.72, 52.69, -0.68);

    private NpgsqlDataSource _dataSource = null!;
    private IReadOnlyList<AnyCarPark> _found = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("all-car-parks.osm"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        _found = await new PostgisAllCarParks(_dataSource).InViewAsync(AroundOakham);
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    [Test]
    public void Then_the_open_air_car_parks_in_view_are_found_though_none_is_a_trailhead() =>
        Assert.That(_found.Select(c => c.Name ?? "(none)").Order(), Is.EqualTo(new[] { "(none)", "Village Hall Car Park" }));

    [Test]
    public void Then_one_drawn_as_an_area_is_marked_inside_it()
    {
        var at = _found.Single(c => c.Name is not null).At;
        Assert.That((at.Latitude, at.Longitude),
            Is.EqualTo((52.6753, -0.7045)).Using<(double, double)>((a, b) => Math.Abs(a.Item1 - b.Item1) < 0.0003 && Math.Abs(a.Item2 - b.Item2) < 0.0005));
    }

    [Test]
    public void Then_one_mapped_as_a_point_is_marked_where_it_is()
    {
        var at = _found.Single(c => c.Name is null).At;
        Assert.That((Math.Round(at.Latitude, 5), Math.Round(at.Longitude, 5)), Is.EqualTo((52.67, -0.7)));
    }

    [Test]
    public async Task Out_of_view_none_are_found() =>
        Assert.That(await new PostgisAllCarParks(_dataSource).InViewAsync(new MapBounds(55, -3, 55.1, -2.9)), Is.Empty);

    [Test]
    public async Task Where_the_map_data_has_no_areas_or_points_none_are_found()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        try
        {
            await using var empty = Database.CreateDataSource(TestDatabase.ConnectionString);
            Assert.That(await new PostgisAllCarParks(empty).InViewAsync(AroundOakham), Is.Empty);
        }
        finally
        {
            OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("all-car-parks.osm"));
        }
    }
}
