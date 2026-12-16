using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

public interface IPathControl
{
    string Path { get; set; }
    event EventHandler? PathChanged;

    void SetFolderName(string name);

    SettingsCard Line { get; }
    FrameworkElement Actions { get; }
}
