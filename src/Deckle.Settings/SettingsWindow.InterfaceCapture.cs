using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Catalog;

namespace Deckle.Settings;

public readonly record struct SettingsPageVisit(string Tag, string Label, bool Loaded, long LoadMs);

public sealed partial class SettingsWindow
{
    private static readonly TimeSpan PageSettleDelay = TimeSpan.FromMilliseconds(300);

    private static readonly TimeSpan PageLoadTimeout = TimeSpan.FromSeconds(3);

    private bool _suppressPageTransition;

    public Task CaptureEachPageAsync(Func<string, string, Task> capturePage)
        => WalkPagesAsync(visit => capturePage(visit.Tag, visit.Label));

    public async Task WalkPagesAsync(
        Func<SettingsPageVisit, Task> visit,
        Action<string, string>? starting = null,
        Func<string, bool>? only = null)
    {
        object? previous = Nav.SelectedItem;
        _suppressPageTransition = true;
        try
        {
            foreach (NavigationViewItem item in PageItems())
            {
                if (only is not null && !only((string)item.Tag)) continue;
                string label = item.Content as string ?? "";
                starting?.Invoke((string)item.Tag, label);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                bool loaded = await ShowPageAsync(item);
                await visit(new SettingsPageVisit((string)item.Tag, label, loaded, clock.ElapsedMilliseconds));

                if (loaded && PageFrame.Content is ISettingsSubpageSample host && host.SampleSubpage() is { } sample)
                {
                    string subTag = $"{sample.Page.FullName}, {sample.Page.Assembly.GetName().Name}";
                    string subLabel = $"{label} › {sample.Label}";
                    starting?.Invoke(subTag, subLabel);
                    clock.Restart();
                    OpenSubpage(sample.Page, sample.Parameter);
                    bool subLoaded = await WaitForPageAsync(sample.Page);
                    await visit(new SettingsPageVisit(subTag, subLabel, subLoaded, clock.ElapsedMilliseconds));
                    ReturnToRailPage();
                    await WaitForPageAsync(Type.GetType((string)item.Tag));
                }
            }
        }
        finally
        {
            if (previous is NavigationViewItem back)
                await ShowPageAsync(back);
            _suppressPageTransition = false;
        }
    }

    private IEnumerable<NavigationViewItem> PageItems()
    {
        static IEnumerable<NavigationViewItem> Walk(IEnumerable<object> items)
        {
            foreach (NavigationViewItem item in items.OfType<NavigationViewItem>())
            {
                if (item.Tag is string) yield return item;
                foreach (NavigationViewItem child in Walk(item.MenuItems))
                    yield return child;
            }
        }

        return Walk(Nav.MenuItems).Concat(Walk(Nav.FooterMenuItems)).ToList();
    }

    private async Task<bool> ShowPageAsync(NavigationViewItem item)
    {
        if (item.Tag is not string tag) return false;
        SelectPage(tag);
        return await WaitForPageAsync(Type.GetType(tag));
    }

    private async Task<bool> WaitForPageAsync(Type? pageType)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        bool loaded = false;
        while (waited.Elapsed < PageLoadTimeout)
        {
            if (PageFrame.Content is FrameworkElement page
                && (pageType is null || page.GetType() == pageType)
                && page.IsLoaded)
            {
                loaded = pageType is not null;
                break;
            }
            await Task.Delay(30);
        }

        await NextFrameAsync();
        await NextFrameAsync();
        await Task.Delay(PageSettleDelay);
        return loaded;
    }

    private static async Task NextFrameAsync()
    {
        var rendered = new TaskCompletionSource();
        void OnRendering(object? sender, object e)
        {
            CompositionTarget.Rendering -= OnRendering;
            rendered.TrySetResult();
        }
        CompositionTarget.Rendering += OnRendering;
        await Task.WhenAny(rendered.Task, Task.Delay(1000));
        CompositionTarget.Rendering -= OnRendering;
    }

    public async Task<bool> ShowPageAsync(Type pageType)
    {
        _suppressPageTransition = true;
        try
        {
            SelectPage($"{pageType.FullName}, {pageType.Assembly.GetName().Name}");
            return await WaitForPageAsync(pageType);
        }
        finally
        {
            _suppressPageTransition = false;
        }
    }

    public FrameworkElement? CurrentPage => PageFrame.Content as FrameworkElement;
}
