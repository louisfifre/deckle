#pragma once

#include <string>
#include <vector>

namespace deckle::rules
{
    struct RuleDefinition
    {
        std::wstring id;
        std::wstring target;
        std::wstring property;
        std::wstring value;
        std::wstring visualState;
    };

    struct ClockLine
    {
        bool isDate = false;
        std::wstring format;
    };

    struct ClockConfiguration
    {
        bool enabled = false;
        std::wstring locale = L"en-US";
        std::vector<ClockLine> upper;
        std::vector<ClockLine> lower;
    };

    struct StartMenuHeightConfiguration
    {
        bool enabled = false;
    };

    struct StartMenuWidthConfiguration
    {
        bool enabled = false;
        bool fill = false;
        double width = 0;
    };

    struct SettingsDocument
    {
        std::vector<RuleDefinition> rules;
        ClockConfiguration clock;
        StartMenuHeightConfiguration startMenuHeight;
        StartMenuWidthConfiguration startMenuWidth;
        std::vector<std::wstring> problems;
    };

    SettingsDocument ParseSettingsDocument(winrt::Windows::Data::Json::JsonObject const& document);
}
