using WendYourWay.Data;

namespace WendYourWay.Web.Planning;

/// <summary>A place marked on the map and clicked (T209, #213): a car park from All car parks, a café or toilets, with its name.</summary>
public sealed record PlaceOnMap(LatLon At, string Name);
