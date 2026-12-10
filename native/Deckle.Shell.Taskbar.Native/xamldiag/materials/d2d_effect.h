#pragma once

#include <windows.graphics.effects.interop.h>
#include <winrt/Windows.Graphics.Effects.h>
#include <winrt/Windows.UI.Composition.h>

namespace deckle::materials
{
    // One Direct2D effect, described the way the compositor reads it.
    //
    // Compositor.CreateEffectFactory takes a graph of IGraphicsEffect objects and
    // asks each, through IGraphicsEffectD2D1Interop, which Direct2D effect it is,
    // what its properties hold and what feeds it. Win2D ships such objects; this
    // DLL lives in another app's process and brings no library with it, so it
    // describes the three effects a material needs itself.
    //
    // The properties are in the order Direct2D numbers them for that effect
    // (D2D1_GAUSSIANBLUR_PROP, D2D1_FLOOD_PROP, D2D1_COMPOSITE_PROP in d2d1effects.h).
    struct D2DEffect : winrt::implements<D2DEffect,
        winrt::Windows::Graphics::Effects::IGraphicsEffect,
        winrt::Windows::Graphics::Effects::IGraphicsEffectSource,
        ABI::Windows::Graphics::Effects::IGraphicsEffectD2D1Interop>
    {
        D2DEffect(GUID const& effect,
                  std::vector<winrt::Windows::Foundation::IInspectable> properties,
                  std::vector<winrt::Windows::Graphics::Effects::IGraphicsEffectSource> sources);

        winrt::hstring Name() const { return m_name; }
        void Name(winrt::hstring const& name) { m_name = name; }

        IFACEMETHODIMP GetEffectId(GUID* id) noexcept override;
        IFACEMETHODIMP GetNamedPropertyMapping(LPCWSTR name, UINT* index,
            ABI::Windows::Graphics::Effects::GRAPHICS_EFFECT_PROPERTY_MAPPING* mapping) noexcept override;
        IFACEMETHODIMP GetPropertyCount(UINT* count) noexcept override;
        IFACEMETHODIMP GetProperty(UINT index, ABI::Windows::Foundation::IPropertyValue** value) noexcept override;
        IFACEMETHODIMP GetSource(UINT index, ABI::Windows::Graphics::Effects::IGraphicsEffectSource** source) noexcept override;
        IFACEMETHODIMP GetSourceCount(UINT* count) noexcept override;

    private:
        GUID m_effect;
        std::vector<winrt::Windows::Foundation::IInspectable> m_properties;
        std::vector<winrt::Windows::Graphics::Effects::IGraphicsEffectSource> m_sources;
        winrt::hstring m_name;
    };

    // `source` blurred by a Gaussian of that standard deviation, in pixels. The
    // border is hard: a soft one fades the picture to nothing along its edges.
    winrt::Windows::Graphics::Effects::IGraphicsEffectSource GaussianBlur(
        winrt::Windows::Graphics::Effects::IGraphicsEffectSource const& source, float deviation);

    // One colour everywhere.
    winrt::Windows::Graphics::Effects::IGraphicsEffectSource Flood(winrt::Windows::UI::Color color);

    // `above` drawn over `below`, each with its own alpha.
    winrt::Windows::Graphics::Effects::IGraphicsEffectSource Over(
        winrt::Windows::Graphics::Effects::IGraphicsEffectSource const& below,
        winrt::Windows::Graphics::Effects::IGraphicsEffectSource const& above);
}
