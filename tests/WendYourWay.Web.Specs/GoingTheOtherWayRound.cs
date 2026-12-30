using Bunit;
using WendYourWay.Data;
using WendYourWay.Data.Planning;
using WendYourWay.Web.Components;
using WendYourWay.Web.Components.Pages;

namespace WendYourWay.Web.Specs;

/// <summary>
/// The planner page: the other way round (T211, #215; user: "I'd like to be able to reverse a route direction from the
/// default when I want to run the other way round", then, for a route to a finish, "Swap start and Finish too"). The Loop
/// card's button runs the route shown the other way, in its place, as a step of the history; pressed again, it's back as
/// it was. A route to a finish runs from the finish back to the start, every one offered, the boxes and pins swapped,
/// nothing found again.
/// </summary>
public class GoingTheOtherWayRound : PlannerPageSpecs
{
    private static readonly LatLon PembrokeLodge = new(51.4436, -0.2963);

    // A 16.4 km route from Kenwood House (Home) to Pembroke Lodge, and another.
    private static readonly PlannedLoop ToPembrokeLodge = Planned with { Line = [KenwoodHouse, ParliamentHill, PembrokeLodge] };
    private static readonly PlannedLoop AlsoToPembrokeLodge = Second with { Line = [KenwoodHouse, PembrokeLodge] };

    private static void TurnRound(IRenderedComponent<Planner> screen) => screen.Find(".pager .turn-round").Click();

    private static void PageOn(IRenderedComponent<Planner> screen) =>
        screen.InvokeAsync(() => screen.FindComponent<MapView>().Instance.PageKey(1)).GetAwaiter().GetResult();

    private IRenderedComponent<Planner> RoutesToPembrokeLodge()
    {
        _planner.Answers = [ToPembrokeLodge, AlsoToPembrokeLodge];
        var screen = Open(KenwoodHouse);
        screen.Find(".finish-search input").Focus();
        ClickAPlace(screen, PembrokeLodge, "Pembroke Lodge");
        screen.WaitForAssertion(() => Assert.That(_map.Invocations["showLoop"][^1].Arguments[0], Is.EqualTo(ToPembrokeLodge)));
        return screen;
    }

    [Test]
    public void A_Loop_offered_can_be_run_the_other_way_round() =>
        Assert.That(OfferThree().FindAll(".pager .bar .save + .turn-round"), Has.Count.EqualTo(1));

    //  T213 (#217; user: "shorten its tooltip to 'Reverse the route direction'").
    [Test]
    public void It_says_what_it_does_in_short() =>
        Assert.That(OfferThree().Find(".pager .turn-round").GetAttribute("title"), Is.EqualTo("Reverse the route direction"));

    [Test]
    public void Pressed_the_Loop_shown_runs_the_other_way_in_its_place()
    {
        var screen = OfferThree();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Is.EqualTo(new[] { Planned })));
        var turned = _planner.Leaning.OtherWayRound(Planned);
        screen.WaitForAssertion(() => Assert.That((_map.Invocations["showLoop"][^1].Arguments[0], Pager(screen)), Is.EqualTo(((object)turned, "1 of 3 · 9.7 km"))));
    }

    [Test]
    public void The_other_Loops_offered_stay_as_they_were()
    {
        var screen = OfferThree();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(1)));
        PageOn(screen);
        screen.WaitForAssertion(() => Assert.That(_map.Invocations["showLoop"][^1].Arguments[0], Is.EqualTo(Second)));
    }

    [Test]
    public void Pressed_again_it_s_back_as_it_was()
    {
        var screen = OfferThree();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(1)));
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_map.Invocations["showLoop"][^1].Arguments[0], Is.EqualTo(Planned)));
    }

    [Test]
    public void Undo_goes_back_to_the_way_it_was()
    {
        var screen = OfferThree();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(1)));
        screen.Find(".pager .undo").Click();
        screen.WaitForAssertion(() => Assert.That(_map.Invocations["showLoop"][^1].Arguments[0], Is.EqualTo(Planned)));
    }

    [Test]
    public void Saved_it_s_saved_the_way_it_s_shown()
    {
        var screen = OfferThree();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(1)));
        SaveAs(screen, "Round the other way");
        screen.WaitForAssertion(() => Assert.That(_saved.Kept[^1].Loop, Is.EqualTo(_planner.Leaning.OtherWayRound(Planned))));
    }

    [Test]
    public void A_Loop_keeps_its_start()
    {
        var screen = OfferThree();
        var asked = _planner.Asked.Count;
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(1)));
        Assert.That((StartText(screen), _planner.Asked.Count), Is.EqualTo(("Home", asked)));
    }

    //  A route to a finish: from the finish back to the start, its boxes and pins swapped.
    [Test]
    public void A_route_to_a_finish_runs_from_the_finish_back_to_the_start()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(((PlannedLoop)_map.Invocations["showLoop"][^1].Arguments[0]!).Line,
            Is.EqualTo(new[] { PembrokeLodge, ParliamentHill, KenwoodHouse })));
    }

    [Test]
    public void Its_boxes_swap()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That((StartText(screen), FinishText(screen)), Is.EqualTo(("Pembroke Lodge", "Home"))));
    }

    [Test]
    public void Its_pins_swap()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That((_map.Invocations["showStart"][^1].Arguments[0], _map.Invocations["showFinish"][^1].Arguments[0]),
            Is.EqualTo(((object)PembrokeLodge, (object)KenwoodHouse))));
    }

    //  Every route offered runs the new way, as the boxes say.
    [Test]
    public void Paged_on_the_next_route_runs_the_new_way_too()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(2)));
        PageOn(screen);
        screen.WaitForAssertion(() => Assert.That(((PlannedLoop)_map.Invocations["showLoop"][^1].Arguments[0]!).Line,
            Is.EqualTo(new[] { PembrokeLodge, KenwoodHouse })));
    }

    //  Unlike Swap, which finds new routes the other way (T094): the same routes, nothing found again.
    [Test]
    public void No_routes_are_found_again()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(_planner.Leaning.TurnedRound, Has.Count.EqualTo(2)));
        Assert.That(_planner.RoutesAsked, Has.Count.EqualTo(1));
    }

    [Test]
    public void Undone_its_boxes_and_pins_are_back()
    {
        var screen = RoutesToPembrokeLodge();
        TurnRound(screen);
        screen.WaitForAssertion(() => Assert.That(StartText(screen), Is.EqualTo("Pembroke Lodge")));
        screen.Find(".pager .undo").Click();
        screen.WaitForAssertion(() => Assert.That((StartText(screen), FinishText(screen), _map.Invocations["showStart"][^1].Arguments[0], _map.Invocations["showFinish"][^1].Arguments[0]),
            Is.EqualTo(("Home", "Pembroke Lodge", (object)KenwoodHouse, (object)PembrokeLodge))));
    }

    private static string? FinishText(IRenderedComponent<Planner> screen) => screen.Find(".finish-search input").GetAttribute("value");
}
