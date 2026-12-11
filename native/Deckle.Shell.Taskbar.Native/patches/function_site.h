#pragma once

#include <array>
#include <string>

namespace deckle::patches
{
    struct FunctionSite
    {
        static constexpr size_t PrologueLength = 16;

        std::wstring id;
        std::wstring module;
        uint32_t timestamp = 0;
        uint32_t imageSize = 0;
        uint32_t rva = 0;
        std::array<uint8_t, PrologueLength> original{};
    };

    bool ReadSite(winrt::Windows::Data::Json::JsonObject const& entry, FunctionSite& site);

    uint8_t* Locate(FunctionSite const& site, std::wstring& reason);

    bool ReadNumber(winrt::Windows::Data::Json::JsonObject const& entry, std::wstring_view key, double& value);
}
