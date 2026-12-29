using WendYourWay.Core.Network;

namespace WendYourWay.Core.Loops;

/// <summary>
/// A route the other way round (T211, #215; user: "I'd like to be able to reverse a route direction from the default
/// when I want to run the other way round"): the same ground, run the opposite way.
/// </summary>
public static class OtherWayRound
{
    /// <summary>
    /// <paramref name="route"/>'s Segments in the opposite order, each gone along the other way, and its stops in the
    /// opposite order, starting where it finished: a Loop where it started, a route to a finish at the finish.
    /// </summary>
    public static Loop Of(NetworkSlice slice, Loop route)
    {
        ArgumentNullException.ThrowIfNull(slice);
        ArgumentNullException.ThrowIfNull(route);
        if (route.Traversals.Count == 0) return route;
        var last = route.Traversals[^1];
        var finish = last.Forward ? slice.Segments[last.Segment].To : slice.Segments[last.Segment].From;
        return new Loop(finish, [.. route.Anchors.Reverse()], [.. route.Traversals.Reverse().Select(t => t with { Forward = !t.Forward })]);
    }
}
