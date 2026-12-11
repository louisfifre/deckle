using System;

namespace Deckle.Shell.TrayMenu;

public abstract record TrayMenuEntry;

public sealed record TrayMenuCommand(string Id, Func<string> Label, Action Invoke) : TrayMenuEntry;

public sealed record TrayMenuSeparator : TrayMenuEntry;
