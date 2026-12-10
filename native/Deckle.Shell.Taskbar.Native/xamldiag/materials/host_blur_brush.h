#pragma once

#include <optional>
#include <string_view>

namespace deckle::materials
{
    // A brush that shows what lies behind the window, blurred and tinted: the
    // look of Acrylic, made by this DLL.
    //
    // Why not XAML's own AcrylicBrush. It turns into its flat fallback colour
    // the moment its window stops being the active one (measured on the Settings
    // app, 2026-12-10), and offers no way to keep the blur. This brush reads the
    // same picture (the host backdrop, what Windows composes behind the window)
    // and decides for itself what a window without the focus shows.
    //
    // A rule asks for it with a value the engine makes itself rather than hands
    // to the XAML parser:
    //
    //   @host-blur tint=#CC2C2C2C tint-light=#D9F3F3F3 radius=30 unfocused=keep
    //
    //   tint       #AARRGGBB (or #RRGGBB, opaque), drawn over the blur; its alpha
    //              is how much of the blurred picture it hides.
    //   tint-light the tint while Windows' apps are in the light theme; without
    //              it, tint serves both themes. The brush follows a change of
    //              theme while it is on screen.
    //   radius     the blur's standard deviation in pixels; 30 is Acrylic's.
    //   unfocused  keep (the default): the blur stays when the window loses the
    //              focus. flat: the brush shows the tint, opaque, as Windows'
    //              own materials do.
    //
    // Whatever the rule says, the brush gives way to two choices a person makes
    // in Windows: with transparency effects off it shows the tint, opaque, and
    // under a contrast theme it paints nothing.
    struct HostBlurOptions
    {
        winrt::Windows::UI::Color tint{ 0xCC, 0x2C, 0x2C, 0x2C };
        std::optional<winrt::Windows::UI::Color> lightTint;
        float radius = 30.0f;
        bool keepUnfocused = true;
    };

    // Whether a rule's value asks for this brush.
    bool IsHostBlur(std::wstring_view value);

    // Reads the value above. Throws winrt::hresult_invalid_argument naming the
    // part that could not be read.
    HostBlurOptions ParseHostBlur(std::wstring_view value);

    // A new brush. On the UI thread of the element it will paint.
    winrt::Windows::UI::Xaml::Media::Brush MakeHostBlurBrush(HostBlurOptions const& options);
}
