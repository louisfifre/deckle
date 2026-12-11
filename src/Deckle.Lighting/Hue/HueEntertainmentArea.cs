namespace Deckle.Lighting;

public sealed record HueEntertainmentArea(
    string Id,
    string Name,
    IReadOnlyList<HueLightPlacement> LightPlacements,
    IReadOnlyList<HueEntertainmentChannel> Channels);

public sealed record HueLightPlacement(
    string LightId,
    string Name,
    double X,
    double Y,
    double Z);

public sealed record HueEntertainmentChannel(
    int ChannelId,
    string? LightId,
    string Name,
    double X,
    double Y,
    double Z,
    IReadOnlyList<string> ServiceIds);
