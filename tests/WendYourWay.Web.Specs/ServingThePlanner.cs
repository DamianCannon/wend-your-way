using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using WendYourWay.Data.Planning;
using WendYourWay.Web.Planning;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using WendYourWay.Data;
using Microsoft.Extensions.DependencyInjection;

namespace WendYourWay.Web.Specs;

/// <summary>What the app sends a browser that opens it.</summary>
public class ServingThePlanner
{
    private WebApplicationFactory<Program> _app = null!;
    private string _page = null!;

    [OneTimeSetUp]
    public async Task Arrange()
    {
        //  "Home" is a public landmark here, overriding whatever the user's own secrets say.
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Home:Latitude"] = "51.5712",
                ["Home:Longitude"] = "-0.1677",
                //  The app migrates its database as it starts (T056): only ever the test one here.
                ["ConnectionStrings:WendYourWay"] = "Host=localhost;Port=5432;Database=cutthrough_test;Username=cutthrough",
            })));
        using var client = _app.CreateClient();
        _page = await client.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    [OneTimeTearDown]
    public void Dispose() => _app.Dispose();

    [Test]
    public void Then_the_planner_opens_on_a_map() =>
        Assert.That(_page, Does.Contain("class=\"map\""));

    //  Only this laptop can reach the app unless the user opts in to their LAN.
    [Test]
    public void Then_it_listens_only_on_this_laptop()
    {
        var urls = _app.Services.GetRequiredService<IConfiguration>()["Urls"];
        Assert.That(urls, Is.Not.Null.And.Not.Empty);
        Assert.That(urls!.Split(';').Select(u => IPAddress.Parse(new Uri(u).Host)), Has.All.Matches<IPAddress>(a => a is not null && IPAddress.IsLoopback(a)));
    }

    //  T022b: the Off-road networks as map tiles, for the part of the map in view. The tile is open
    //  Atlantic, which the integration specs that share cutthrough_test never fill (T205).
    [Test]
    public async Task Then_it_serves_the_Off_road_networks_as_tiles()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/tiles/offroad/14/7000/5000", UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync()),
            Is.EqualTo((HttpStatusCode.OK, "application/json", "{\"lines\":[]}")));
    }

    //  T067: the cafés and toilets in view, for the overlay; none in the test database's map data.
    [Test]
    public async Task Then_it_serves_the_cafes_and_toilets_in_view()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/amenities?south=51.425&west=-0.32&north=51.465&east=-0.23", UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync()),
            Is.EqualTo((HttpStatusCode.OK, "application/json", "[]")));
    }

    //  T219 (#223): a café's website and opening hours, for its popup; none said where the map has none.
    [Test]
    public async Task Then_a_cafe_comes_with_its_website_and_opening_hours()
    {
        var cafes = new Cafes([
            new Amenity(AmenityKind.Cafe, "Spec Café", new LatLon(51.44, -0.27), new Uri("https://www.example.com/cafe"), "Mo-Su 09:00-17:00"),
            new Amenity(AmenityKind.Toilets, null, new LatLon(51.45, -0.28)),
        ]);
        using var app = _app.WithWebHostBuilder(host => host.ConfigureTestServices(services => services.AddSingleton<IAmenities>(cafes)));
        using var client = app.CreateClient();
        Assert.That(await client.GetStringAsync(new Uri("/amenities?south=51.425&west=-0.32&north=51.465&east=-0.23", UriKind.Relative)),
            Is.EqualTo("""[{"kind":"cafe","name":"Spec Café","lat":51.44,"lon":-0.27,"website":"https://www.example.com/cafe","hours":"Mo-Su 09:00-17:00"},"""
                + """{"kind":"toilets","name":null,"lat":51.45,"lon":-0.28,"website":null,"hours":null}]"""));
    }

    private sealed class Cafes(IReadOnlyList<Amenity> found) : IAmenities
    {
        public Task<IReadOnlyList<Amenity>> InViewAsync(MapBounds view, CancellationToken cancellationToken = default) => Task.FromResult(found);
    }

    [TestCase("south=51.465&west=-0.32&north=51.425&east=-0.23", Description = "south of north")]
    [TestCase("south=51&west=-1&north=52&east=0", Description = "wider than zoom 11")]
    public async Task Then_a_view_that_s_wrong_or_too_large_is_refused(string query)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/amenities?" + query, UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    //  T207 (#211): the nature reserves in view, for the overlay that shows them from zoom 11, as wide as a wide
    //  screen sees there. The view is open
    //  Atlantic, which the integration specs that share cutthrough_test never fill.
    [Test]
    public async Task Then_it_serves_the_nature_reserves_in_view()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/nature-reserves?south=49&west=-27.9&north=49.9&east=-26", UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync()),
            Is.EqualTo((HttpStatusCode.OK, "application/json", "[]")));
    }

    [TestCase("south=51.465&west=-0.32&north=51.425&east=-0.23", Description = "south of north")]
    [TestCase("south=51&west=-2.5&north=51.5&east=0", Description = "wider than a wide screen at zoom 11")]
    [TestCase("south=51&west=-1&north=52.5&east=0", Description = "taller than a tall screen at zoom 11")]
    public async Task Then_a_view_of_nature_reserves_that_s_wrong_or_too_large_is_refused(string query)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/nature-reserves?" + query, UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    //  T208 (#212): every open-air car park in view, for the overlay that shows them from zoom 14, as big as a very
    //  wide screen sees there. The view is open Atlantic, which the integration specs that share cutthrough_test never fill.
    [Test]
    public async Task Then_it_serves_all_the_car_parks_in_view()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/all-car-parks?south=49&west=-27.9&north=49.2&east=-27.5", UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync()),
            Is.EqualTo((HttpStatusCode.OK, "application/json", "[]")));
    }

    [TestCase("south=51.465&west=-0.32&north=51.425&east=-0.23", Description = "south of north")]
    [TestCase("south=51&west=-1&north=51.2&east=-0.4", Description = "wider than a very wide screen at zoom 14")]
    [TestCase("south=51&west=-1&north=51.3&east=-0.8", Description = "taller than a very tall screen at zoom 14")]
    public async Task Then_a_view_of_all_car_parks_that_s_wrong_or_too_large_is_refused(string query)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/all-car-parks?" + query, UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    //  T209 (#213): each overlay read from the app says the most it shows in a view, so the map can say "zoom in to
    //  see them all" when it has that many. Open Atlantic, as above.
    [TestCase("/amenities", "500")]
    [TestCase("/nature-reserves", "300")]
    [TestCase("/all-car-parks", "1500")]
    [TestCase("/gaps-in-osm", "1000")]
    public async Task Then_an_overlay_says_the_most_it_shows_in_a_view(string path, string most)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri(path + "?south=49&west=-27.9&north=49.1&east=-27.7", UriKind.Relative));
        Assert.That((response.StatusCode, response.Headers.TryGetValues("X-Most-In-View", out var said) ? said.Single() : null),
            Is.EqualTo((HttpStatusCode.OK, most)));
    }

    //  T185: the gaps in OSM in view, for the overlay that shows them from zoom 14.
    [Test]
    public async Task Then_it_serves_the_gaps_in_OSM_in_view()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/gaps-in-osm?south=51.49&west=-0.17&north=51.52&east=-0.10", UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, (await response.Content.ReadAsStringAsync())[0]),
            Is.EqualTo((HttpStatusCode.OK, "application/json", (char)91)));
    }

    [TestCase("south=51.52&west=-0.17&north=51.49&east=-0.10", Description = "south of north")]
    [TestCase("south=51.3&west=-0.5&north=51.7&east=0.2", Description = "wider than zoom 12")]
    public async Task Then_a_view_of_gaps_that_s_wrong_or_too_large_is_refused(string query)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/gaps-in-osm?" + query, UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    //  T188 (#192): the Hotspots of the Activity chosen, all of them, for the overlay.
    [TestCase("run")]
    [TestCase("gravel-ride")]
    [TestCase("trail-ride")]
    public async Task Then_it_serves_the_hotspots_of_each_Activity(string activity)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/hotspots?activity=" + activity, UriKind.Relative));
        Assert.That((response.StatusCode, response.Content.Headers.ContentType?.MediaType, (await response.Content.ReadAsStringAsync())[0]),
            Is.EqualTo((HttpStatusCode.OK, "application/json", (char)91)));
    }

    [TestCase("activity=swim")]
    [TestCase("")]
    public async Task Then_hotspots_of_an_Activity_it_doesn_t_know_are_refused(string query)
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/hotspots?" + query, UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Then_a_tile_that_doesn_t_exist_is_not_found()
    {
        using var client = _app.CreateClient();
        using var response = await client.GetAsync(new Uri("/tiles/offroad/3/8/0", UriKind.Relative));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    //  A web page elsewhere can't reach the app by pointing its own host name at this laptop
    //  (DNS rebinding): requests for any host but this one are refused.
    [Test]
    public async Task Then_requests_for_another_host_are_refused()
    {
        using var client = _app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Host = "attacker.example";
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    //  Compared as a yes/no, so a failure can never print anyone's real home.
    [Test]
    public void Then_home_comes_from_configuration() =>
        Assert.That(_app.Services.GetRequiredService<PlannerSettings>().Home?.Latitude == 51.5712, Is.True,
            "home wasn't the configured landmark");

    //  Home reaches the browser only through calls to the map, never written into the page.
    [Test]
    public void Then_the_page_never_carries_home_in_its_markup() =>
        Assert.That(_page, Does.Not.Contain("51.571").And.Not.Contain("0.167"));

    //  If the connection to the app breaks, the page says so rather than freezing silently.
    [Test]
    public void Then_the_page_can_say_when_the_app_has_stopped_responding() =>
        Assert.That(_page, Does.Contain("id=\"blazor-error-ui\""));

    //  The explanation page, and its diagram from the app's own files.
    [Test]
    public async Task Then_it_serves_how_WendYourWay_works_with_its_diagram()
    {
        using var client = _app.CreateClient();
        var page = await client.GetStringAsync(new Uri("/how-it-works", UriKind.Relative));
        using var diagram = await client.GetAsync(new Uri("/img/how-it-works.svg", UriKind.Relative));
        Assert.That((page.Contains("How Wend Your Way works", StringComparison.Ordinal), diagram.StatusCode, diagram.Content.Headers.ContentType?.MediaType),
            Is.EqualTo((true, HttpStatusCode.OK, "image/svg+xml")));
    }
}
