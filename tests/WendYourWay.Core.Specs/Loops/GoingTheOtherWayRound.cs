using WendYourWay.Core.Loops;
using WendYourWay.Core.Specs.Support;

namespace WendYourWay.Core.Specs.Loops;

/// <summary>
/// The other way round (T211, #215; user: "I'd like to be able to reverse a route direction from the default when I
/// want to run the other way round"): the same Segments, in the opposite order and each the other way, its stops in
/// the opposite order, starting where it finished.
/// </summary>
public class GoingTheOtherWayRound
{
    //  A grid of paths, 300 m blocks across and 200 m down. The Loop: S, A, B (its stop), E, H (its stop), G, F, C, S.
    //  The route to a finish: S, A, B (its stop), E, H, its finish.
    private static readonly AsciiNetwork Grid = AsciiNetwork.Parse("""
        S-----A-----B
        |     |     |
        |     |     |
        C-----D-----E
        |     |     |
        |     |     |
        F-----G-----H
        """);

    private static readonly Loop Round = new(Grid.Node('S'), [Grid.Node('B'), Grid.Node('H')], Grid.Walk("SABEHGFCS"));

    private static readonly Loop ToAFinish = new(Grid.Node('S'), [Grid.Node('B')], Grid.Walk("SABEH"));

    private static string Junctions(Loop loop) =>
        new([.. GeneratingALoop.JunctionsAlong(Grid.Slice, loop).Select(Grid.NameOf)]);

    [Test]
    public void A_Loop_goes_round_the_other_way() =>
        Assert.That(Junctions(OtherWayRound.Of(Grid.Slice, Round)), Is.EqualTo("SCFGHEBAS"));

    [Test]
    public void Its_stops_come_in_the_other_order() =>
        Assert.That(OtherWayRound.Of(Grid.Slice, Round).Anchors.Select(Grid.NameOf), Is.EqualTo(new[] { 'H', 'B' }));

    [Test]
    public void A_Loop_still_starts_where_it_did() =>
        Assert.That(Grid.NameOf(OtherWayRound.Of(Grid.Slice, Round).Start), Is.EqualTo('S'));

    [Test]
    public void A_route_to_a_finish_starts_at_the_finish_and_ends_at_the_start()
    {
        var back = OtherWayRound.Of(Grid.Slice, ToAFinish);
        Assert.That((Grid.NameOf(back.Start), Junctions(back)), Is.EqualTo(('H', "HEBAS")));
    }

    [Test]
    public void Each_Segment_is_gone_along_the_other_way() =>
        Assert.That(OtherWayRound.Of(Grid.Slice, Round).Traversals, Is.EqualTo(Round.Traversals.Reverse().Select(t => t with { Forward = !t.Forward })));

    [Test]
    public void Turned_round_twice_it_s_as_it_was()
    {
        var twice = OtherWayRound.Of(Grid.Slice, OtherWayRound.Of(Grid.Slice, ToAFinish));
        Assert.That((twice.Start, twice.Anchors, twice.Traversals), Is.EqualTo((ToAFinish.Start, ToAFinish.Anchors, ToAFinish.Traversals)));
    }

    [Test]
    public void With_no_Segments_it_s_as_it_was() =>
        Assert.That(OtherWayRound.Of(Grid.Slice, new Loop(Grid.Node('S'), [], [])).Start, Is.EqualTo(Grid.Node('S')));
}
