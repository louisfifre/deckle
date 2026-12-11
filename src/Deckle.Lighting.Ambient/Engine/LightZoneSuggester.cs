using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

public static class LightZoneSuggester
{
    private const double NeutralDeadband = 0.15;

    public static LightZone Suggest(HueLightPlacement placement)
    {
        double ax = Math.Abs(placement.X);
        double az = Math.Abs(placement.Z);

        if (ax < NeutralDeadband && az < NeutralDeadband) return LightZone.None;

        if (ax >= az)
        {
            return placement.X < 0 ? LightZone.Left : LightZone.Right;
        }
        else
        {
            return placement.Z > 0 ? LightZone.Top : LightZone.Bottom;
        }
    }
}
