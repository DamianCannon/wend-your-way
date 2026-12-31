using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Places;
using Npgsql;

namespace WendYourWay.Integration.Specs.Data;

/// <summary>
/// The green areas places are named after (T210, #214; GreenAreaRules, shared by the search and the Trailheads' names):
/// a park, wood, heath, common, forest or nature reserve, named in the map, found by the search; a golf course or
/// recreation ground, named too, not. On Fixtures/named-green.osm, with OS Open Names from Fixtures/open-names.
/// </summary>
[TestFixture]
[NonParallelizable]
public class NamingPlacesAfterGreenAreas
{
    private NpgsqlDataSource _dataSource = null!;
    private PlacesLoaded _loaded = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("named-green.osm"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        _loaded = await PlacesImport.LoadAsync(_dataSource, OpenNames.Files(Fixtures.Path("open-names")));
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource?.Dispose();

    [Test]
    public async Task Then_the_search_has_the_map_s_green_areas_and_no_others()
    {
        await using var command = _dataSource.CreateCommand("select name from places.names where kind = 'Park' order by name");
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        Assert.That((names, _loaded.GreenAreas), Is.EqualTo((new[] { "Spec Common", "Spec Forest", "Spec Heath", "Spec Park", "Spec Reserve", "Spec Wood" }, 6L)));
    }

    //  T215 (#219): the Trailheads' side. A car park with no name of its own, in the middle of each area, takes the
    //  nearest green area's name within 500 m: its own area's, or, in the golf course or the recreation ground, the
    //  nature reserve's, the nearest that counts (some 170 m and 440 m off). One named keeps its name; one 1 km off
    //  any green area is a "Car park".
    [Test]
    public async Task Then_car_parks_are_named_after_the_nearest_of_them()
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var parks = new NpgsqlCommand("""
            insert into network.trailheads (osm_kind, osm_id, name, geom, network_id, network_m)
            select 'point', id, name, ST_Transform(ST_SetSRID(ST_MakePoint(lon, lat), 4326), 27700), 1, 10000
              from (values (1, null, -0.7385, 52.6709), (2, null, -0.7345, 52.6709), (3, null, -0.7305, 52.6709),
                           (4, null, -0.7265, 52.6709), (5, null, -0.7225, 52.6709), (6, null, -0.7185, 52.6709),
                           (7, null, -0.7145, 52.6709), (8, null, -0.7105, 52.6709),
                           (9, 'Its Own Car Park', -0.7385, 52.6709), (10, null, -0.7385, 52.6800)) as p (id, name, lon, lat)
            """, connection, transaction))
        {
            await parks.ExecuteNonQueryAsync();
        }
        await TrailheadsPhase.LabelAsync(connection, transaction, "network", CancellationToken.None);

        await using var command = new NpgsqlCommand("select label from network.trailheads order by osm_id", connection, transaction);
        await using var reader = await command.ExecuteReaderAsync();
        var labels = new List<string>();
        while (await reader.ReadAsync()) labels.Add(reader.GetString(0));
        Assert.That(labels, Is.EqualTo(new[]
        {
            "Spec Park", "Spec Wood", "Spec Heath", "Spec Common", "Spec Forest", "Spec Reserve",
            "Spec Reserve", "Spec Reserve", "Its Own Car Park", "Car park",
        }));
    }
}
