namespace Deckle.Diagnostics;

[System.Flags]
public enum Keywords : long
{
    None      = 0,
    Lifecycle = 0x1,
    Capture   = 0x2,
    Pipeline  = 0x4,
    Push      = 0x8,
    Heartbeat = 0x10,
    Windowing = 0x20,
    Threading = 0x40,
    Theme     = 0x80,
    Resource  = 0x100,
    Network   = 0x200,
}
