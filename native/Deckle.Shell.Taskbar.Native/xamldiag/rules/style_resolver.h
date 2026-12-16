#pragma once

namespace deckle::rules
{
    struct ResolvedSetter
    {
        winrt::Windows::UI::Xaml::DependencyProperty property{ nullptr };
        winrt::Windows::Foundation::IInspectable value{ nullptr };
    };

    // Adapted from Windhawk's windows-11-taskbar-styler mod, GPL-3.0
    // XAML parsing needs a UI thread, and a Style and its values belong to the thread that made them
    ResolvedSetter ResolveSetter(std::wstring_view type, std::wstring_view property, std::wstring_view value);

    bool IsShareable(winrt::Windows::Foundation::IInspectable const& value);
}
