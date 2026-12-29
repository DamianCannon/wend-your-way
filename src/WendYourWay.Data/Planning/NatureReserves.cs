using Npgsql;

namespace WendYourWay.Data.Planning;

/// <summary>
/// A nature reserve on the map (T207): its name, if it has one, its size in hectares, and its outline as
/// GeoJSON (a MultiPolygon in WGS84), simplified to what the view can show.
/// </summary>
public sealed record NatureReserve(string? Name, double AreaHa, string Outline);

/// <summary>Finds the nature reserves in view (T207, #211), for the overlay that shows them.</summary>
public interface INatureReserves
{
    /// <summary>The reserves in <paramref name="view"/>, biggest first, at most <see cref="PostgisNatureReserves.MostInView"/>.</summary>
    Task<IReadOnlyList<NatureReserve>> InViewAsync(MapBounds view, CancellationToken cancellationToken = default);
}

/// <summary>
/// The areas the import keeps as <c>leisure=nature_reserve</c> (osm.areas). None where the map data has no
/// areas table (a test database).
/// </summary>
public sealed class PostgisNatureReserves(NpgsqlDataSource dataSource) : INatureReserves
{
    /// <summary>The most in one view: a county's worth at the overlay's zoom holds a few dozen.</summary>
    public const int MostInView = 300;

    /// <summary>Outlines are simplified to this share of the view's width: a few metres at zoom 15, tens at zoom 11.</summary>
    private const double SimplifiedTo = 1.0 / 2000;

    public async Task<IReadOnlyList<NatureReserve>> InViewAsync(MapBounds view, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(view);
        await using (var exists = dataSource.CreateCommand("select to_regclass('osm.areas') is not null"))
        {
            if (await exists.ExecuteScalarAsync(cancellationToken) is not true) return [];
        }

        await using var query = dataSource.CreateCommand("""
            select a.tags->>'name', ST_Area(a.geom::geography) / 10000,
                   ST_AsGeoJSON(ST_Multi(ST_SimplifyPreserveTopology(a.geom, @tolerance)), 6)
              from osm.areas a
             where a.geom && ST_MakeEnvelope(@west, @south, @east, @north, 4326)
               and a.tags->>'leisure' = 'nature_reserve'
             order by 2 desc
             limit @most
            """);
        query.Parameters.Add(new NpgsqlParameter("west", view.West));
        query.Parameters.Add(new NpgsqlParameter("south", view.South));
        query.Parameters.Add(new NpgsqlParameter("east", view.East));
        query.Parameters.Add(new NpgsqlParameter("north", view.North));
        query.Parameters.Add(new NpgsqlParameter("tolerance", (view.East - view.West) * SimplifiedTo));
        query.Parameters.Add(new NpgsqlParameter("most", MostInView));

        var found = new List<NatureReserve>();
        await using var reader = await query.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            found.Add(new NatureReserve(reader.IsDBNull(0) ? null : reader.GetString(0), reader.GetDouble(1), reader.GetString(2)));
        }
        return found;
    }
}
