using WendYourWay.Core.Places;

namespace WendYourWay.Core.Specs.Places;

/// <summary>
/// A café's website from the map (T219, #223; user: "with cafes I suppose most of them don't have urls that we could link
/// to?"): about a quarter have one. OpenStreetMap is anyone's to edit, so only a plain web address is linked to.
/// </summary>
public class LinkingToACafe
{
    [Test]
    public void A_web_address_is_linked_to() =>
        Assert.That(Websites.Of("https://www.example.com/cafe"), Is.EqualTo(new Uri("https://www.example.com/cafe")));

    //  A few of the map's (26 of some 6,600) leave out the https://.
    [TestCase("www.example.com", "https://www.example.com/")]
    [TestCase(" example.co.uk/cafe ", "https://example.co.uk/cafe")]
    public void One_with_no_scheme_is_taken_as_https(string tagged, string linked) =>
        Assert.That(Websites.Of(tagged), Is.EqualTo(new Uri(linked)));

    [TestCase(null)]
    [TestCase("  ")]
    [TestCase("ask at the counter")]
    [TestCase("javascript:alert(1)")]
    [TestCase("data:text/html,<script>alert(1)</script>")]
    [TestCase("file:///C:/Windows")]
    [TestCase("mailto:cafe@example.com")]
    public void Anything_else_is_not(string? tagged) => Assert.That(Websites.Of(tagged), Is.Null);
}
