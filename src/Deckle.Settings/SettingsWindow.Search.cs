using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed partial class SettingsWindow
{
    private const double SearchIconZoneWidth = 180.0;
    private const double SearchInlineZoneWidth = 204.0;

    private enum SearchPresentation { Inline, Icon, Overlay }
    private SearchPresentation _searchPresentation = SearchPresentation.Inline;

    private const int MaxSuggestions = 7;

    private void InitializeSearch()
    {
        RootGrid.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler(OnRootPointerPressed), handledEventsToo: true);

        RootGrid.Loaded += (_, _) => PageFrame.Focus(FocusState.Programmatic);

        InitializeTitleBarProbe();
    }

    private void OnSearchZoneSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double zone = e.NewSize.Width;
        switch (_searchPresentation)
        {
            case SearchPresentation.Inline when zone < SearchIconZoneWidth:
                SetSearchPresentation(SearchPresentation.Icon, zone);
                break;
            case SearchPresentation.Icon or SearchPresentation.Overlay
                when zone >= SearchInlineZoneWidth:
                SetSearchPresentation(SearchPresentation.Inline, zone);
                break;
        }
        ScheduleTitleBarProbe();
    }

    private void OnSearchIconClick(object sender, RoutedEventArgs e)
    {
        SetSearchPresentation(SearchPresentation.Overlay, SearchZone.ActualWidth);
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void SetSearchPresentation(SearchPresentation target, double zoneWidth)
    {
        if (target == _searchPresentation) return;
        DeckleSettingsSource.Log.SearchPresentationChanged(
            _searchPresentation.ToString(), target.ToString(), (int)zoneWidth);
        _searchPresentation = target;

        if (target == SearchPresentation.Overlay)
        {
            SearchZone.Children.Remove(SearchBox);
            SearchOverlay.Child = SearchBox;
            SearchBox.Visibility = Visibility.Visible;
            SearchOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            if (SearchOverlay.Child == SearchBox)
            {
                SearchOverlay.Child = null;
                SearchZone.Children.Insert(0, SearchBox);
            }
            SearchOverlay.Visibility = Visibility.Collapsed;
            SearchBox.Visibility = target == SearchPresentation.Inline
                ? Visibility.Visible : Visibility.Collapsed;
        }
        SearchIconButton.Visibility = target == SearchPresentation.Inline
            ? Visibility.Collapsed : Visibility.Visible;

        ScheduleTitleBarProbe();
    }

    private void OnSearchBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape || SearchBox.IsSuggestionListOpen) return;
        ReleaseSearchFocus("escape");
        e.Handled = true;
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!IsFocusInSearch()) return;
        if (e.OriginalSource is DependencyObject src &&
            (IsWithin(src, SearchZone) || IsWithin(src, SearchOverlay))) return;
        ReleaseSearchFocus("pointer");
    }

    private void OnSearchBoxLostFocus(object sender, RoutedEventArgs e)
    {
        if (_searchPresentation != SearchPresentation.Overlay) return;
        DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "settings-search-dismiss",
            callback: () =>
            {
                if (_searchPresentation != SearchPresentation.Overlay) return;
                if (IsFocusInSearch() || SearchBox.IsSuggestionListOpen) return;
                SetSearchPresentation(SearchPresentation.Icon, SearchZone.ActualWidth);
            },
            rejectSource: "SETTINGS", rejectWhat: "search overlay dismissal");
    }

    private void ReleaseSearchFocus(string via)
    {
        if (_searchPresentation == SearchPresentation.Overlay)
            SetSearchPresentation(SearchPresentation.Icon, SearchZone.ActualWidth);
        if (!PageFrame.Focus(FocusState.Programmatic))
            _ = FocusManager.TryMoveFocusAsync(FocusNavigationDirection.Next);
        DeckleSettingsSource.Log.SearchFocusReleased(via);
    }

    private bool IsFocusInSearch()
        => FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused &&
           (IsWithin(focused, SearchZone) || IsWithin(focused, SearchOverlay));

    private static bool IsWithin(DependencyObject node, DependencyObject root)
    {
        for (DependencyObject? d = node; d is not null; d = VisualTreeHelper.GetParent(d))
            if (ReferenceEquals(d, root)) return true;
        return false;
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;

        RunSearch();
    }

    private void RunSearch()
    {
        string query = SearchBox.Text ?? string.Empty;
        string[] tokens = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            SearchBox.ItemsSource = null;
            return;
        }

        (IReadOnlyList<SettingSearchHit> hits, int total) =
            SettingsSearchIndex.Search(query, MaxSuggestions);
        DeckleSettingsSource.Log.SearchExecuted(query.Length, total);

        var rows = new List<SettingSuggestion>(hits.Count + 1);
        foreach (SettingSearchHit hit in hits)
            rows.Add(ToSuggestion(hit, tokens));

        if (total == 0)
            rows.Add(new SettingSuggestionNotice { Text = Loc.Get("Settings_Search_NoResults") });
        else if (total > hits.Count)
            rows.Add(new SettingSuggestionNotice
            {
                Text = Loc.Format("Settings_Search_MoreResults_Format", total - hits.Count),
            });

        SearchBox.ItemsSource = rows;
    }

    private static SettingSuggestionHit ToSuggestion(SettingSearchHit hit, string[] tokens)
        => new()
        {
            PageTag = hit.PageTag,
            CardTag = hit.CardTag,
            Glyph = hit.PageGlyph,
            Label = hit.Label,
            LabelSegments = SegmentLabel(hit.Label, tokens),
            Secondary = hit.Description is null
                ? hit.PageLabel
                : $"{hit.PageLabel} · {hit.Description}",
        };

    private static IReadOnlyList<SuggestionTextSegment> SegmentLabel(string label, string[] tokens)
    {
        var matched = new bool[label.Length];
        foreach (string token in tokens)
        {
            int from = 0;
            while (from <= label.Length - token.Length)
            {
                int idx = label.IndexOf(token, from, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                for (int i = idx; i < idx + token.Length; i++) matched[i] = true;
                from = idx + token.Length;
            }
        }

        var segments = new List<SuggestionTextSegment>();
        int start = 0;
        for (int i = 1; i <= label.Length; i++)
        {
            if (i == label.Length || matched[i] != matched[start])
            {
                segments.Add(new SuggestionTextSegment(label.Substring(start, i - start), matched[start]));
                start = i;
            }
        }
        return segments;
    }

    private void OnSearchSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is SettingSuggestionHit hit)
            sender.Text = hit.Label;
    }

    private void OnSearchQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is SettingSuggestionHit hit)
            NavigateToHit(hit);
    }

    private void NavigateToHit(SettingSuggestionHit hit)
    {
        NavigationViewItem? navItem = FindNavItem(hit.PageTag);
        if (navItem is null) return;

        DeckleSettingsSource.Log.SearchNavigated();
        DeckleSettingsSource.Log.SearchNavigatedDetail(hit.PageTag, hit.CardTag);

        ExpandAncestorsOf(navItem);
        if (ReferenceEquals(Nav.SelectedItem, navItem)) ReturnToRailPage();
        Nav.SelectedItem = navItem;

        if (PageFrame.Content is not FrameworkElement page) return;

        SearchBox.Text = string.Empty;
        if (_searchPresentation == SearchPresentation.Overlay)
            SetSearchPresentation(SearchPresentation.Icon, SearchZone.ActualWidth);

        if (page.IsLoaded)
        {
            DispatcherQueue.TryEnqueueObserved(
                operation: "ui-update", caller: "settings-search-scroll",
                callback: () => ScrollToCard(page, hit.CardTag),
                rejectSource: "SETTINGS", rejectWhat: "search scroll-to");
        }
        else
        {
            void OnPageLoaded(object s, RoutedEventArgs e)
            {
                page.Loaded -= OnPageLoaded;
                ScrollToCard(page, hit.CardTag);
            }
            page.Loaded += OnPageLoaded;
        }
    }

    private static void ScrollToCard(FrameworkElement page, string cardTag)
    {
        FrameworkElement? card = FindVisualDescendantByTag(page, cardTag);
        if (card is null) return;
        card.StartBringIntoView();
        card.Focus(FocusState.Programmatic);
    }

    private NavigationViewItem? FindNavItem(string pageTag)
    {
        NavigationViewItem? found = FindNavItem(Nav.MenuItems, pageTag);
        return found ?? FindNavItem(Nav.FooterMenuItems, pageTag);
    }

    private static NavigationViewItem? FindNavItem(IList<object> items, string pageTag)
    {
        foreach (var item in items.OfType<NavigationViewItem>())
        {
            if (item.Tag as string == pageTag) return item;
            NavigationViewItem? nested = FindNavItem(item.MenuItems, pageTag);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static FrameworkElement? FindVisualDescendantByTag(DependencyObject root, string tag)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe && fe.Tag as string == tag) return fe;
            var found = FindVisualDescendantByTag(child, tag);
            if (found is not null) return found;
        }
        return null;
    }
}
