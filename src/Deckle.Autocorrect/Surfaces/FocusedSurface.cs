namespace Deckle.Autocorrect;

public sealed record FocusedSurface(string ProcessName, bool IsPassword, bool IsTextEditable, string Probe = "")
{
    public static readonly FocusedSurface Unknown = new(string.Empty, IsPassword: false, IsTextEditable: false);
}
