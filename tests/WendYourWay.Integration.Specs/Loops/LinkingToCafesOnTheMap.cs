using WendYourWay.Data;
using WendYourWay.Data.Building;
using WendYourWay.Data.Planning;
using Npgsql;

namespace WendYourWay.Integration.Specs.Loops;

/// <summary>
/// A café clicked on the map (T219, #223; user: "with cafes I suppose most of them don't have urls that we could link
/// to?"): its website, however the map tags it, if it's a web address, and its opening hours, for the popup. On
/// Fixtures/cafes.osm.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LinkingToCafesOnTheMap
{
    private NpgsqlDataSource _dataSource = null!;
    private IReadOnlyList<Amenity> _found = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        TestDatabase.Wipe();
        Migrations.Apply(TestDatabase.ConnectionString);
        OsmImport.Run(Tools.Osm2pgsql, TestDatabase.ConnectionString, Fixtures.Path("cafes.osm"));
        _dataSource = Database.CreateDataSource(TestDatabase.ConnectionString);
        _found = await new PostgisAmenities(_dataSource).InViewAsync(new MapBounds(52.66, -0.74, 52.68, -0.72));
    }

    [OneTimeTearDown]
    public void Dispose() => _dataSource?.Dispose();

    private Amenity Named(string name) => _found.Single(a => a.Name == name);

    [Test]
    public void Then_a_cafe_has_its_website() =>
        Assert.That(Named("Spec Café").Website, Is.EqualTo(new Uri("https://www.example.com/spec-cafe")));

    [TestCase("Contact Café", "https://www.example.org/")]
    [TestCase("Url Café", "https://example.net/")]
    public void Then_one_tagged_another_way_has_it_too(string name, string website) =>
        Assert.That(Named(name).Website, Is.EqualTo(new Uri(website)));

    [Test]
    public void Then_one_that_isnt_a_web_address_has_none() => Assert.That(Named("Tricky Café").Website, Is.Null);

    [Test]
    public void Then_a_cafe_has_its_opening_hours() =>
        Assert.That(_found.Select(a => (a.Name, a.Hours)), Is.EquivalentTo(new (string?, string?)[]
        {
            ("Spec Café", "Mo-Fr 08:00-17:00; Sa,Su 09:00-16:00"), ("Contact Café", null), ("Url Café", null),
            ("Tricky Café", null), (null, null), (null, null),
        }));
}
