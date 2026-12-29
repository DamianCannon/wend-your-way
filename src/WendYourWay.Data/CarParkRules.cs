namespace WendYourWay.Data;

/// <summary>
/// Which car parks anyone may use (PLAN T208, from the Trailheads' rules of T060): SQL conditions on a row's
/// <c>tags</c>, shared by the Trailheads and the All car parks overlay so they can't drift apart.
/// </summary>
internal static class CarParkRules
{
    /// <summary>Not marked private, customers-only, permit-only or the like, nor multi-storey, underground or a garage.</summary>
    internal const string OpenToAll = """
        coalesce(tags->>'access', '') not in ('private', 'customers', 'permit', 'no', 'residents', 'delivery', 'destination')
           and coalesce(tags->>'parking', '') not in ('multi-storey', 'underground', 'rooftop', 'garage', 'garages', 'carports', 'sheds', 'lane')
        """;
}
