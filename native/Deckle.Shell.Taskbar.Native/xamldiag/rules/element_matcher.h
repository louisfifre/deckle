#pragma once

#include "selector.h"

namespace deckle::rules
{
    // Adapted from Windhawk's windows-11-taskbar-styler mod, GPL-3.0
    bool MatchesSelector(winrt::Windows::UI::Xaml::FrameworkElement const& element, const Selector& selector);

    winrt::Windows::UI::Xaml::VisualStateGroup FindVisualStateGroup(
        winrt::Windows::UI::Xaml::FrameworkElement const& element, std::wstring_view name);
}
