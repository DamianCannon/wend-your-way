using Npgsql;

namespace WendYourWay.Data.Planning;

/// <summary>An open-air car park on the map (PLAN T208, #212), Trailhead or not: its name, if it has one, and where it is.</summary>
public sealed record AnyCarPark(string? Name, LatLon At);

/// <summary>Finds every open-air car park in view (PLAN T208), for the All car parks overlay.</summary>
public interface IAllCarParks
{
    /// <summary>The car parks in <paramref name="view"/>, at most <see cref="PostgisAllCarParks.MostInView"/>, nearest its middle first.</summary>
    Task<IReadOnlyList<AnyCarPark>> InViewAsync(MapBounds view, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads them from osm.areas and osm.points: those <see cref="CarParkRules.OpenToAll"/>, and only on open ground
/// (no parking tag, or surface), so not the street-side bays and laybys OSM also tags as parking. An area is
/// marked on a point inside it, found as the Trailheads' are. None where the map data has neither table (a test database).
/// </summary>
public sealed class PostgisAllCarParks(NpgsqlDataSource dataSource) : IAllCarParks
{
    /// <summary>The most in one view: a very wide screen over central London at zoom 14 holds about 1,200.</summary>
    public const int MostInView = 1500;

    public async Task<IReadOnlyList<AnyCarPark>> InViewAsync(MapBounds view, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(view);
        await using (var exists = dataSource.CreateCommand("select to_regclass('osm.areas') is not null and to_regclass('osm.points') is not null"))
        {
            if (await exists.ExecuteScalarAsync(cancellationToken) is not true) return [];
        }

        var middle = view.Middle;
        await using var query = dataSource.CreateCommand($"""
            with seen as (select ST_MakeEnvelope(@west, @south, @east, @north, 4326) as box,
                                 ST_SetSRID(ST_MakePoint(@lon, @lat), 4326) as middle),
            parks as (
                select a.tags, a.geom from osm.areas a, seen
                 where a.geom && seen.box and a.tags->>'amenity' = 'parking'
                union all
                select p.tags, p.geom from osm.points p, seen
                 where p.geom && seen.box and p.tags->>'amenity' = 'parking'
            ), nearest as (
                select parks.tags, parks.geom from parks, seen
                 where {CarParkRules.OpenToAll}
                   and coalesce(tags->>'parking', 'surface') = 'surface'
                 order by parks.geom <-> seen.middle
                 limit @most
            )
            select tags->>'name', ST_Y(at), ST_X(at)
              from nearest, lateral (select ST_Transform(ST_PointOnSurface(ST_Transform(geom, 27700)), 4326) as at) marked
            """);
        query.Parameters.Add(new NpgsqlParameter("west", view.West));
        query.Parameters.Add(new NpgsqlParameter("south", view.South));
        query.Parameters.Add(new NpgsqlParameter("east", view.East));
        query.Parameters.Add(new NpgsqlParameter("north", view.North));
        query.Parameters.Add(new NpgsqlParameter("lon", middle.Longitude));
        query.Parameters.Add(new NpgsqlParameter("lat", middle.Latitude));
        query.Parameters.Add(new NpgsqlParameter("most", MostInView));

        var found = new List<AnyCarPark>();
        await using var reader = await query.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            found.Add(new AnyCarPark(reader.IsDBNull(0) ? null : reader.GetString(0), new LatLon(reader.GetDouble(1), reader.GetDouble(2))));
        }
        return found;
    }
}
