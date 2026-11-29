using Npgsql;
using WendYourWay.Data;
using WendYourWay.Data.Outings;

namespace WendYourWay.Integration.Specs.Outings;

/// <summary>
/// Your usual runs (T195, #199; STORY-052; user: "Your usual run, wended"; chose a "Usual" filter in Outings): a run
/// back where it began, run much the same way at least three times (its start within 300 m, its length within 10%, its
/// line within 300 m), each listed once, its latest, with how often, most run first. Outings written straight into
/// app.outings: no map needed.
/// </summary>
[TestFixture]
[NonParallelizable]
public class FindingUsualRuns
{
    private NpgsqlDataSource _dataSource = null!;
    private IReadOnlyList<UsualRun> _usual = null!;
    private readonly Dictionary<string, int> _ids = [];

    // A square loop of the given side from (x, y), in metres on the grid, its corners nudged by `off` metres.
    private static string Square(double x, double y, double side, double off = 0) => FormattableString.Invariant(
        $"LINESTRING({x} {y}, {x + side + off} {y}, {x + side} {y + side + off}, {x} {y + side}, {x + off} {y + off})");

    private async Task Run(string name, string kind, string line, int daysAgo)
    {
        await using var insert = _dataSource.CreateCommand("""
            insert into app.outings (name, source_file, track_hash, started_at, geom, kind, activity)
            values (@name, 'spec', @name, now() - make_interval(days => @days), ST_GeomFromText(@line, 27700), @kind::outing_kind,
                    case when @kind in ('run', 'walk', 'hike') then 'run'::activity when @kind = 'gravel_ride' then 'gravel_ride'::activity end)
            returning id
            """);
        insert.Parameters.Add(new NpgsqlParameter("name", name));
        insert.Parameters.Add(new NpgsqlParameter("kind", kind));
        insert.Parameters.Add(new NpgsqlParameter("line", line));
        insert.Parameters.Add(new NpgsqlParameter("days", daysAgo));
        _ids[name] = (int)(await insert.ExecuteScalarAsync())!;
    }

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        // The usual: a 4 km square, run four times, each a little differently.
        await Run("Square 1", "run", Square(530_000, 180_000, 1000), 40);
        await Run("Square 2", "run", Square(530_000, 180_000, 1000, 30), 30);
        await Run("Square 3", "walk", Square(530_020, 180_020, 1000), 20);
        await Run("Square 4", "run", Square(530_000, 180_000, 1000, -40), 10);
        // Another, run three times, the latest only 5 days ago.
        await Run("Other 1", "run", Square(540_000, 180_000, 1500), 25);
        await Run("Other 2", "run", Square(540_000, 180_000, 1500, 20), 15);
        await Run("Other 3", "run", Square(540_000, 180_000, 1500, -20), 5);
        // Twice only: not usual.
        await Run("Twice 1", "run", Square(550_000, 180_000, 800), 12);
        await Run("Twice 2", "run", Square(550_000, 180_000, 800, 10), 11);
        // From the usual's start but a fifth longer, a ride the same way, and the usual's line not back at its start.
        await Run("Longer", "run", Square(530_000, 180_000, 1200), 3);
        await Run("Ride", "gravel_ride", Square(530_000, 180_000, 1000), 2);
        await Run("Ride 2", "gravel_ride", Square(530_000, 180_000, 1000, 10), 2);
        await Run("Open", "run", "LINESTRING(530000 180000, 531000 180000, 531000 181000, 530000 181000, 530000 180300)", 1);
        _usual = await new PostgisOutingViews(_dataSource).UsualAsync();
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource.Dispose();

    [Test]
    public void Each_is_listed_once_its_latest_with_how_often_most_run_first() =>
        Assert.That(_usual, Is.EqualTo(new[] { new UsualRun(_ids["Square 4"], 4), new UsualRun(_ids["Other 3"], 3) }));
}
