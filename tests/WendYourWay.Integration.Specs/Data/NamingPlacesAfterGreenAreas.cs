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
}
