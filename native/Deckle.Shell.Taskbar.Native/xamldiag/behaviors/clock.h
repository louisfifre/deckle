#pragma once

#include "../rules/rule_document.h"

namespace deckle::behaviors
{
    enum class ClockBlock
    {
        None,
        Upper,
        Lower,
    };

    ClockBlock ClassifyClockBlock(winrt::Windows::UI::Xaml::FrameworkElement const& element);

    std::wstring FormatClockBlock(const rules::ClockConfiguration& configuration, ClockBlock block);

    int64_t CurrentMinute();
}
