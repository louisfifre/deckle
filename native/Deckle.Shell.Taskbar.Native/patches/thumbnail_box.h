#pragma once

#include "function_site.h"

#include <optional>
#include <vector>

namespace deckle::patches
{
    struct ThumbnailBox
    {
        FunctionSite site;
        double maxWidth = 0;
        double maxHeight = 0;
    };

    std::optional<ThumbnailBox> ParseThumbnailBox(winrt::Windows::Data::Json::JsonObject const& document,
                                                  std::vector<std::wstring>& problems);

    void ApplyThumbnailBox(std::optional<ThumbnailBox> const& box);

    bool RestoreThumbnailBox();

    bool ThumbnailBoxInPlace();
}
