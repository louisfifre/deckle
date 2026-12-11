using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

public enum AmbientStartFailure
{
    Other,

    NoClientKey,

    NoEntertainmentArea,
}

internal static class AmbientStartFailures
{
    public static AmbientStartFailure From(Exception ex) => ex switch
    {
        HueEntertainmentUnavailableException { Reason: HueEntertainmentUnavailableReason.NoClientKey }
            => AmbientStartFailure.NoClientKey,
        HueEntertainmentUnavailableException { Reason: HueEntertainmentUnavailableReason.NoEntertainmentArea }
            => AmbientStartFailure.NoEntertainmentArea,
        _ => AmbientStartFailure.Other,
    };

    public static string LogReason(Exception ex) => From(ex) switch
    {
        AmbientStartFailure.NoClientKey         => "no_client_key",
        AmbientStartFailure.NoEntertainmentArea => "no_entertainment_area",
        _                                       => "exception",
    };
}
