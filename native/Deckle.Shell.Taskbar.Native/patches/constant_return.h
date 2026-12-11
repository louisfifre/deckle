#pragma once

#include "function_site.h"

#include <vector>

namespace deckle::patches
{
    struct ConstantReturn
    {
        FunctionSite site;
        double value = 0;
    };

    std::vector<ConstantReturn> Parse(winrt::Windows::Data::Json::JsonObject const& document,
                                      std::vector<std::wstring>& problems);

    bool Apply(std::vector<ConstantReturn> const& set);

    size_t RestoreAll();
}
