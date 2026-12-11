using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

public sealed record SettingDescriptor
{
    public required SettingKind Kind { get; init; }

    public required string LabelKey { get; init; }

    public string? Glyph { get; init; }

    public bool IsAdvanced { get; init; }

    public SettingArgs? Args { get; init; }

    public required Func<object?> GetValue { get; init; }
    public required Action<object?> SetValue { get; init; }

    public Func<object?>? Default { get; init; }

    public Func<bool>? EnabledWhen { get; init; }
    public Func<bool>? VisibleWhen { get; init; }

    public Func<string?>? Advisory { get; init; }

    public Func<XamlRoot, Task<bool>>? ConfirmOnEnable { get; init; }
}
