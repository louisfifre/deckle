namespace Deckle.Lighting;

// CLIP v1 does not tell Room, Zone and Entertainment groups apart: all use group_id and the same /action payload.
public sealed record HueGroup(string Id, string Name, string Type, int LightsCount)
{
    public string DisplayLabel => LightsCount switch
    {
        0 => $"{Name} ({Type}, no lights)",
        1 => $"{Name} ({Type}, 1 light)",
        _ => $"{Name} ({Type}, {LightsCount} lights)",
    };
}
