using System.Text.Json;
using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Data;

/// <summary>
/// Nature reserves on the map (T207, #211; user: "I wonder if it's possible to show nature reserves on the map
/// much like car parks or cafes?"): those in a view, with their names, sizes and outlines, from the areas the
/// import keeps. On Fixtures/nature-reserves.osm: a named reserve of about 18 ha (way 200), an unnamed one
/// (201), a park (202) and a reserve far away (203).
/// </summary>
[TestFixture]
[NonParallelizable]
public class ShowingNatureReserves
{
    private static readonly MapBounds AroundOakham = new(52.66, -0.72, 52.69, -0.68);

    private NpgsqlDataSource _dataSource = null!;
    private IReadOnlyList<NatureReserve> _found = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("nature-reserves.osm"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        _found = await new PostgisNatureReserves(_dataSource).InViewAsync(AroundOakham);
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    [Test]
    public void Then_the_reserves_in_view_are_found_and_not_the_park() =>
        Assert.That(_found.Select(r => r.Name ?? "(none)").Order(), Is.EqualTo(new[] { "(none)", "Hambleton Wood Reserve" }));

    [Test]
    public void Then_a_reserve_says_how_big_it_is() =>
        Assert.That(_found.Single(r => r.Name is not null).AreaHa, Is.EqualTo(18.0).Within(0.5));

    [Test]
    public void Then_the_biggest_comes_first_so_the_smaller_are_drawn_over_it() =>
        Assert.That(_found.Select(r => r.AreaHa), Is.Ordered.Descending);

    [Test]
    public void Then_its_outline_runs_round_its_corners()
    {
        using var outline = JsonDocument.Parse(_found.Single(r => r.Name is not null).Outline);
        var ring = outline.RootElement.GetProperty("coordinates")[0][0].EnumerateArray()
            .Select(p => (Lon: p[0].GetDouble(), Lat: p[1].GetDouble())).ToList();
        Assert.That((outline.RootElement.GetProperty("type").GetString(), ring.Min(p => p.Lat), ring.Max(p => p.Lat), ring.Min(p => p.Lon), ring.Max(p => p.Lon)),
            Is.EqualTo(("MultiPolygon", 52.68, 52.684, -0.7, -0.694)));
    }

    [Test]
    public async Task Out_of_view_none_are_found() =>
        Assert.That(await new PostgisNatureReserves(_dataSource).InViewAsync(new MapBounds(55, -3, 55.1, -2.9)), Is.Empty);

    //  A view of a city holds hundreds of thousands of areas and a few hundred reserves: read on their own.
    [Test]
    public async Task Then_the_import_indexes_the_reserves_on_their_own() =>
        Assert.That(await ReserveIndexes(), Is.EqualTo(1));

    [Test]
    public async Task A_map_imported_before_has_them_indexed_as_the_app_starts()
    {
        await using (var undo = _dataSource.CreateCommand("""
            do $$ declare i text; begin
              for i in select indexname from pg_indexes where schemaname = 'osm' and tablename = 'areas' and indexdef like '%nature_reserve%'
              loop execute format('drop index osm.%I', i); end loop;
            end $$;
            delete from schemaversions where scriptname like '%0057_nature_reserves%';
            """))
        {
            await undo.ExecuteNonQueryAsync();
        }
        try
        {
            Migrations.Apply(TestDatabase.ConnectionString);
            Assert.That(await ReserveIndexes(), Is.EqualTo(1));
        }
        finally
        {
            OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("nature-reserves.osm"));
        }
    }

    private async Task<long> ReserveIndexes()
    {
        await using var count = _dataSource.CreateCommand(
            "select count(*) from pg_indexes where schemaname = 'osm' and tablename = 'areas' and indexdef like '%nature_reserve%'");
        return (long)(await count.ExecuteScalarAsync())!;
    }

    [Test]
    public async Task Where_the_map_data_has_no_areas_none_are_found()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        try
        {
            await using var empty = Database.CreateDataSource(TestDatabase.ConnectionString);
            Assert.That(await new PostgisNatureReserves(empty).InViewAsync(AroundOakham), Is.Empty);
        }
        finally
        {
            OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("nature-reserves.osm"));
        }
    }
}
