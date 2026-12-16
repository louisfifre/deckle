#pragma once

#include <string>
#include <string_view>
#include <vector>

namespace deckle::rules
{
    // Adapted from Windhawk's windows-11-taskbar-styler mod, GPL-3.0, https://github.com/ramensoftware/windhawk-mods/blob/main/mods/windows-11-taskbar-styler.wh.cpp

    struct PropertyFilter
    {
        std::wstring property;
        std::wstring value;
    };

    struct ElementMatcher
    {
        bool anyAncestors = false;
        std::wstring typeName;
        std::wstring name;
        std::wstring visualStateGroup;
        int index = 0;
        std::vector<PropertyFilter> filters;
    };

    struct Selector
    {
        std::vector<ElementMatcher> path;
    };

    std::wstring AdjustTypeName(std::wstring_view type);

    bool ParseSelector(std::wstring_view text, Selector& selector, std::wstring& error);

    std::wstring DescribeSelector(const Selector& selector);
}
