using System.Text.Json.Serialization;

namespace Deckle.Core;

public readonly record struct HotkeyChord(HotkeyModifiers Modifiers, uint ScanCode)
{
    [JsonIgnore]
    public bool IsComplete => Modifiers != HotkeyModifiers.None && ScanCode != 0;
}
