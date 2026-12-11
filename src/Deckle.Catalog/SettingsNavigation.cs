using System;
using System.Collections.Generic;

namespace Deckle.Catalog;

public static class SettingsNavigation
{
    public static Action<string>? GoToPage { get; set; }

    public static Action<Type, object?>? OpenSubpage { get; set; }

    public static Func<Type, IReadOnlyList<SettingsBreadcrumbSegment>?>? BreadcrumbFor { get; set; }
}

public interface ISettingsSubpageSample
{
    SettingsSubpage? SampleSubpage();
}

public sealed record SettingsSubpage(Type Page, object? Parameter, string Label);

public sealed record SettingsBreadcrumbSegment(string Label, string? PageTag);
