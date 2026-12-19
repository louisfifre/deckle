#pragma once

#include "../rules/property_override.h"

namespace deckle::behaviors
{
    class StartMenuWidthHold : public std::enable_shared_from_this<StartMenuWidthHold>
    {
    public:
        static std::shared_ptr<StartMenuWidthHold> TryCreate(
            winrt::Windows::UI::Xaml::FrameworkElement const& element,
            bool fill, double width,
            std::shared_ptr<rules::OverrideCounters> counters);

        ~StartMenuWidthHold();

        void Release();

        bool IsTargetGone() const;
        void* TargetIdentity() const { return m_identity; }

        static double Fit(bool fill, double wanted, double room);

    private:
        StartMenuWidthHold() = default;
        void Attach(winrt::Windows::UI::Xaml::FrameworkElement const& frameRoot,
                    winrt::Windows::UI::Xaml::FrameworkElement const& menu);
        void Update(const wchar_t* reason);
        void AfterNextLayout(void (StartMenuWidthHold::*step)());
        void OnLaidOutVisible();
        void Verify();

        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_frameRoot;
        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_menu;
        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_host;
        winrt::weak_ref<winrt::Windows::UI::Xaml::Window> m_window;
        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_content;
        void* m_identity = nullptr;
        std::shared_ptr<rules::OverrideCounters> m_counters;
        std::vector<std::shared_ptr<rules::PropertyOverride>> m_overrides;
        winrt::event_token m_visibilityToken{};
        winrt::event_token m_windowSizeToken{};
        winrt::event_token m_hostSizeToken{};
        winrt::event_token m_layoutToken{};
        bool m_layoutPending = false;
        bool m_applied = false;
        bool m_released = false;
        bool m_fill = false;
        double m_wanted = 0;
        double m_room = -1;
        double m_width = 0;
    };
}
