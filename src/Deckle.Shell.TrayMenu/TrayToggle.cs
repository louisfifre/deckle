using System;

namespace Deckle.Shell.TrayMenu;

public sealed record TrayToggle(string Id, string Label, Func<bool> IsOn, Action Toggle) : TrayMenuEntry;
