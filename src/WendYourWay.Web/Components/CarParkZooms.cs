using WendYourWay.Web.Planning;

namespace WendYourWay.Web.Components;

/// <summary>
/// The zooms car parks show from (T210, #214): the Car parks layer's Trailheads, read by <see cref="StartsAround"/>, and
/// the All car parks overlay's. The app's own, told to the map so its key says the same, and in the planner's words.
/// </summary>
public sealed record CarParkZooms(int CarParks, int AllCarParks)
{
    /// <summary>The app's.</summary>
    public static CarParkZooms OfTheApp { get; } = new(StartsAround.CarParkZoom, AllCarParksZoom);

    /// <summary>The least zoom the All car parks overlay shows at: every car park, so close in.</summary>
    public const int AllCarParksZoom = 14;
}
