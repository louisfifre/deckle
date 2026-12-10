#include "pch.h"
#include "host_blur_brush.h"
#include "d2d_effect.h"
#include "../../log.h"
#include "../../util.h"

#include <winrt/Windows.UI.ViewManagement.h>

namespace
{
    namespace wuc = winrt::Windows::UI::Core;
    namespace wucomp = winrt::Windows::UI::Composition;
    namespace wux = winrt::Windows::UI::Xaml;
    namespace wuxm = winrt::Windows::UI::Xaml::Media;
    namespace wuv = winrt::Windows::UI::ViewManagement;
    using deckle::materials::HostBlurOptions;

    constexpr std::wstring_view kPrefix = L"@host-blur";
    constexpr wchar_t kBackdropSource[] = L"backdrop";

    // What the brush paints at a given moment.
    enum class Look
    {
        None,   // nothing: the surface stays as its app drew it
        Blur,
        Flat,
    };

    struct HostBlurBrush : wuxm::XamlCompositionBrushBaseT<HostBlurBrush>
    {
        explicit HostBlurBrush(HostBlurOptions const& options) : m_options(options) {}

        // XAML calls this when the brush first paints an element on screen.
        void OnConnected()
        {
            try
            {
                auto window = wux::Window::Current();
                m_compositor = window.Compositor();
                m_dispatcher = window.Dispatcher();

                if (!m_options.keepUnfocused)
                {
                    auto core = window.CoreWindow();
                    m_active = core.ActivationMode() != wuc::CoreWindowActivationMode::Deactivated;
                    m_activated = core.Activated(winrt::auto_revoke,
                        [weak = get_weak()](wuc::CoreWindow const&, wuc::WindowActivatedEventArgs const& args)
                        {
                            if (auto self = weak.get())
                            {
                                self->m_active = args.WindowActivationState() != wuc::CoreWindowActivationState::Deactivated;
                                self->Show();
                            }
                        });
                }

                // The person's own choices in Windows: the theme, transparency
                // effects, a contrast theme. Each can change while the window is
                // open, and Windows says so on a thread of its own.
                m_themeChanged = m_settings.ColorValuesChanged(winrt::auto_revoke,
                    [weak = get_weak()](auto const&, auto const&) { ShowLater(weak); });
                m_effectsChanged = m_settings.AdvancedEffectsEnabledChanged(winrt::auto_revoke,
                    [weak = get_weak()](auto const&, auto const&) { ShowLater(weak); });
                m_contrastChanged = m_accessibility.HighContrastChanged(winrt::auto_revoke,
                    [weak = get_weak()](auto const&, auto const&) { ShowLater(weak); });

                Show();
            }
            catch (winrt::hresult_error const& error)
            {
                deckle::Log(deckle::LogLevel::Warning, L"host_blur_failed", L"The blur behind a window could not be built, so the surface keeps a flat colour",
                            { { L"hr", deckle::util::HandleText(static_cast<uint32_t>(error.code().value)) },
                              { L"message", std::wstring(error.message()) } });
            }
        }

        void OnDisconnected()
        {
            m_activated.revoke();
            m_themeChanged.revoke();
            m_effectsChanged.revoke();
            m_contrastChanged.revoke();
            if (auto brush = CompositionBrush())
            {
                CompositionBrush(nullptr);
                brush.Close();
            }
            m_compositor = nullptr;
            m_dispatcher = nullptr;
            m_shown.reset();
        }

    private:
        static void ShowLater(winrt::weak_ref<HostBlurBrush> const& weak)
        {
            auto self = weak.get();
            if (!self) return;
            auto dispatcher = self->m_dispatcher;
            if (!dispatcher) return;
            dispatcher.RunAsync(wuc::CoreDispatcherPriority::Normal, [weak]
            {
                if (auto brush = weak.get()) brush->Show();
            });
        }

        void Show()
        {
            if (!m_compositor) return;
            try
            {
                // A contrast theme owns every colour: the brush paints nothing.
                // Transparency effects turned off in Windows mean no blur anywhere.
                const Look look = m_accessibility.HighContrast() ? Look::None
                    : !m_settings.AdvancedEffectsEnabled() || !(m_active || m_options.keepUnfocused) ? Look::Flat
                    : Look::Blur;
                const winrt::Windows::UI::Color tint = Tint();
                if (m_shown && m_shown->first == look && m_shown->second == tint) return;

                auto previous = CompositionBrush();
                CompositionBrush(look == Look::None ? nullptr : look == Look::Blur ? Blur(tint) : Flat(tint));
                if (previous) previous.Close();
                m_shown = std::pair{ look, tint };
            }
            catch (winrt::hresult_error const& error)
            {
                deckle::Log(deckle::LogLevel::Warning, L"host_blur_failed", L"The blur behind a window could not be built, so the surface keeps a flat colour",
                            { { L"hr", deckle::util::HandleText(static_cast<uint32_t>(error.code().value)) },
                              { L"message", std::wstring(error.message()) } });
            }
        }

        // The tint of the theme the apps are in. Windows answers a black
        // background for the dark theme and a white one for the light theme.
        winrt::Windows::UI::Color Tint()
        {
            if (!m_options.lightTint) return m_options.tint;
            const auto background = m_settings.GetColorValue(wuv::UIColorType::Background);
            const bool light = background.R + background.G + background.B > 3 * 128;
            return light ? *m_options.lightTint : m_options.tint;
        }

        // The host backdrop, blurred, under the tint.
        wucomp::CompositionBrush Blur(winrt::Windows::UI::Color tint)
        {
            wucomp::CompositionEffectSourceParameter backdrop{ kBackdropSource };
            auto graph = deckle::materials::Over(
                deckle::materials::GaussianBlur(backdrop, m_options.radius),
                deckle::materials::Flood(tint));

            auto brush = m_compositor.CreateEffectFactory(graph.as<winrt::Windows::Graphics::Effects::IGraphicsEffect>()).CreateBrush();
            brush.SetSourceParameter(kBackdropSource, m_compositor.CreateHostBackdropBrush());
            return brush;
        }

        wucomp::CompositionBrush Flat(winrt::Windows::UI::Color tint)
        {
            tint.A = 0xFF;
            return m_compositor.CreateColorBrush(tint);
        }

        HostBlurOptions m_options;
        wucomp::Compositor m_compositor{ nullptr };
        wuc::CoreDispatcher m_dispatcher{ nullptr };
        wuv::UISettings m_settings;
        wuv::AccessibilitySettings m_accessibility;
        std::optional<std::pair<Look, winrt::Windows::UI::Color>> m_shown;
        bool m_active = true;
        wuc::CoreWindow::Activated_revoker m_activated;
        wuv::UISettings::ColorValuesChanged_revoker m_themeChanged;
        wuv::UISettings::AdvancedEffectsEnabledChanged_revoker m_effectsChanged;
        wuv::AccessibilitySettings::HighContrastChanged_revoker m_contrastChanged;
    };

    int HexDigit(wchar_t c)
    {
        if (c >= L'0' && c <= L'9') return c - L'0';
        if (c >= L'a' && c <= L'f') return c - L'a' + 10;
        if (c >= L'A' && c <= L'F') return c - L'A' + 10;
        return -1;
    }

    winrt::Windows::UI::Color ParseColour(std::wstring_view text)
    {
        const bool shaped = (text.size() == 7 || text.size() == 9) && text.front() == L'#';
        uint32_t number = 0;
        for (size_t i = 1; shaped && i < text.size(); ++i)
        {
            const int digit = HexDigit(text[i]);
            if (digit < 0) throw winrt::hresult_invalid_argument(L"@host-blur: a tint is not #AARRGGBB or #RRGGBB");
            number = number << 4 | static_cast<uint32_t>(digit);
        }
        if (!shaped) throw winrt::hresult_invalid_argument(L"@host-blur: a tint is not #AARRGGBB or #RRGGBB");
        if (text.size() == 7) number |= 0xFF000000;
        return { static_cast<uint8_t>(number >> 24), static_cast<uint8_t>(number >> 16),
                 static_cast<uint8_t>(number >> 8), static_cast<uint8_t>(number) };
    }
}

namespace deckle::materials
{
    bool IsHostBlur(std::wstring_view value)
    {
        return value.starts_with(kPrefix)
            && (value.size() == kPrefix.size() || value[kPrefix.size()] == L' ');
    }

    HostBlurOptions ParseHostBlur(std::wstring_view value)
    {
        HostBlurOptions options;
        std::wstring_view rest = value.substr(kPrefix.size());
        while (!rest.empty())
        {
            const size_t start = rest.find_first_not_of(L' ');
            if (start == std::wstring_view::npos) break;
            const size_t end = rest.find(L' ', start);
            const std::wstring_view part = rest.substr(start, end == std::wstring_view::npos ? end : end - start);
            rest = end == std::wstring_view::npos ? std::wstring_view{} : rest.substr(end);

            const size_t equals = part.find(L'=');
            const std::wstring_view key = part.substr(0, equals);
            const std::wstring_view text = equals == std::wstring_view::npos ? std::wstring_view{} : part.substr(equals + 1);

            if (key == L"tint") options.tint = ParseColour(text);
            else if (key == L"tint-light") options.lightTint = ParseColour(text);
            else if (key == L"radius")
            {
                wchar_t* stop = nullptr;
                const std::wstring number(text);
                options.radius = wcstof(number.c_str(), &stop);
                if (number.empty() || *stop != L'\0' || options.radius < 0 || options.radius > 250)
                    throw winrt::hresult_invalid_argument(L"@host-blur: radius is not a number from 0 to 250");
            }
            else if (key == L"unfocused" && (text == L"keep" || text == L"flat")) options.keepUnfocused = text == L"keep";
            else throw winrt::hresult_invalid_argument(L"@host-blur: unknown part " + winrt::hstring(part));
        }
        return options;
    }

    wuxm::Brush MakeHostBlurBrush(HostBlurOptions const& options)
    {
        return winrt::make<HostBlurBrush>(options);
    }
}
