namespace Deckle.Lighting;

public sealed record HueLight(string Id, string Name, string Type, bool Reachable)
{
    public string DisplayLabel => Reachable ? Name : $"{Name} (offline)";
}
