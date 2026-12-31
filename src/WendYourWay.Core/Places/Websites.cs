using System.Text.RegularExpressions;

namespace WendYourWay.Core.Places;

/// <summary>A place's website from the map (T219, #223), linked to only if it's a plain web address: OSM is anyone's to edit.</summary>
public static partial class Websites
{
    /// <summary>The web address a website tag gives, or none: http or https, or a bare domain taken as https.</summary>
    public static Uri? Of(string? tagged)
    {
        var website = tagged?.Trim();
        if (string.IsNullOrEmpty(website)) return null;
        if (BareDomain().IsMatch(website)) website = "https://" + website;
        return Uri.TryCreate(website, UriKind.Absolute, out var linked) && linked.Scheme is "http" or "https" ? linked : null;
    }

    // "www.example.com" or "example.co.uk/cafe": a domain and maybe a path, with no scheme and no spaces.
    [GeneratedRegex(@"^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+(/\S*)?$")]
    private static partial Regex BareDomain();
}
