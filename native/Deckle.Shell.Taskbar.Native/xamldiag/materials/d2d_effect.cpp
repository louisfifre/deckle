#include "pch.h"
#include "d2d_effect.h"

namespace
{
    namespace wf = winrt::Windows::Foundation;
    namespace wge = winrt::Windows::Graphics::Effects;

    // The effects' class ids, as d2d1effects.h declares them. Written out here:
    // the header only declares them, and their definitions come with a library
    // this DLL has no other use for.
    constexpr GUID kGaussianBlur{ 0x1feb6d69, 0x2fe6, 0x4ac9, { 0x8c, 0x58, 0x1d, 0x7f, 0x93, 0xe7, 0xa6, 0xa5 } };
    constexpr GUID kFlood{ 0x61c23c20, 0xae69, 0x4d8e, { 0x94, 0xcf, 0x50, 0x07, 0x8d, 0xf6, 0x38, 0xf2 } };
    constexpr GUID kComposite{ 0x48fc9f51, 0xf6ac, 0x48f1, { 0x8b, 0x58, 0x3b, 0x28, 0xac, 0x46, 0xf7, 0x6d } };

    constexpr uint32_t kBlurOptimizationBalanced = 1;   // D2D1_GAUSSIANBLUR_OPTIMIZATION_BALANCED
    constexpr uint32_t kBorderModeHard = 1;             // D2D1_BORDER_MODE_HARD
    constexpr uint32_t kCompositeSourceOver = 0;        // D2D1_COMPOSITE_MODE_SOURCE_OVER
}

namespace deckle::materials
{
    D2DEffect::D2DEffect(GUID const& effect, std::vector<wf::IInspectable> properties, std::vector<wge::IGraphicsEffectSource> sources)
        : m_effect(effect), m_properties(std::move(properties)), m_sources(std::move(sources))
    {
    }

    IFACEMETHODIMP D2DEffect::GetEffectId(GUID* id) noexcept
    {
        if (!id) return E_POINTER;
        *id = m_effect;
        return S_OK;
    }

    // Only a property the compositor animates needs a name, and none is animated.
    IFACEMETHODIMP D2DEffect::GetNamedPropertyMapping(LPCWSTR, UINT*, ABI::Windows::Graphics::Effects::GRAPHICS_EFFECT_PROPERTY_MAPPING*) noexcept
    {
        return E_INVALIDARG;
    }

    IFACEMETHODIMP D2DEffect::GetPropertyCount(UINT* count) noexcept
    {
        if (!count) return E_POINTER;
        *count = static_cast<UINT>(m_properties.size());
        return S_OK;
    }

    IFACEMETHODIMP D2DEffect::GetProperty(UINT index, ABI::Windows::Foundation::IPropertyValue** value) noexcept
    {
        if (!value) return E_POINTER;
        *value = nullptr;
        if (index >= m_properties.size()) return E_BOUNDS;
        try
        {
            *value = static_cast<ABI::Windows::Foundation::IPropertyValue*>(
                winrt::detach_abi(m_properties[index].as<wf::IPropertyValue>()));
            return S_OK;
        }
        catch (...) { return winrt::to_hresult(); }
    }

    IFACEMETHODIMP D2DEffect::GetSource(UINT index, ABI::Windows::Graphics::Effects::IGraphicsEffectSource** source) noexcept
    {
        if (!source) return E_POINTER;
        *source = nullptr;
        if (index >= m_sources.size()) return E_BOUNDS;
        wge::IGraphicsEffectSource copy = m_sources[index];
        *source = static_cast<ABI::Windows::Graphics::Effects::IGraphicsEffectSource*>(winrt::detach_abi(copy));
        return S_OK;
    }

    IFACEMETHODIMP D2DEffect::GetSourceCount(UINT* count) noexcept
    {
        if (!count) return E_POINTER;
        *count = static_cast<UINT>(m_sources.size());
        return S_OK;
    }

    wge::IGraphicsEffectSource GaussianBlur(wge::IGraphicsEffectSource const& source, float deviation)
    {
        return winrt::make<D2DEffect>(kGaussianBlur,
            std::vector<wf::IInspectable>{
                wf::PropertyValue::CreateSingle(deviation),
                wf::PropertyValue::CreateUInt32(kBlurOptimizationBalanced),
                wf::PropertyValue::CreateUInt32(kBorderModeHard) },
            std::vector<wge::IGraphicsEffectSource>{ source });
    }

    wge::IGraphicsEffectSource Flood(winrt::Windows::UI::Color color)
    {
        // Red, green, blue and alpha from 0 to 1, alpha not yet multiplied in.
        const float channels[4]{ color.R / 255.0f, color.G / 255.0f, color.B / 255.0f, color.A / 255.0f };
        return winrt::make<D2DEffect>(kFlood,
            std::vector<wf::IInspectable>{ wf::PropertyValue::CreateSingleArray(channels) },
            std::vector<wge::IGraphicsEffectSource>{});
    }

    wge::IGraphicsEffectSource Over(wge::IGraphicsEffectSource const& below, wge::IGraphicsEffectSource const& above)
    {
        return winrt::make<D2DEffect>(kComposite,
            std::vector<wf::IInspectable>{ wf::PropertyValue::CreateUInt32(kCompositeSourceOver) },
            std::vector<wge::IGraphicsEffectSource>{ below, above });
    }
}
