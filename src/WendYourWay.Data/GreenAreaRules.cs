namespace WendYourWay.Data;

/// <summary>
/// The green areas a place is named after (T210, #214): a SQL condition on <c>osm.areas</c> as <c>a</c>, shared by the
/// Trailheads' names (a car park called after the park or wood it's in) and the search's green places, so they can't
/// drift apart. Not the Trailheads' "beside green" rule, which counts other ground too, on purpose.
/// </summary>
internal static class GreenAreaRules
{
    /// <summary>A park, common, nature reserve, forest, wood or heath.</summary>
    internal const string Named = """
        (a.tags->>'leisure' in ('park', 'common', 'nature_reserve')
               or a.tags->>'landuse' = 'forest' or a.tags->>'natural' in ('wood', 'heath'))
        """;
}
