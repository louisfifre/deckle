#pragma once

#include "../rules/property_override.h"

namespace deckle::behaviors
{
    // XAML clips an element whose Height exceeds its layout slot, and centres one that fits a stretched slot
    class StartMenuHeightHold : public std::enable_shared_from_this<StartMenuHeightHold>
    {
    public:
        static std::shared_ptr<StartMenuHeightHold> TryCreate(
            winrt::Windows::UI::Xaml::FrameworkElement const& element,
            std::shared_ptr<rules::OverrideCounters> counters);

        ~StartMenuHeightHold();

        void Release();

        bool IsTargetGone() const;
        void* TargetIdentity() const { return m_identity; }

        static bool IsFrameRoot(winrt::Windows::UI::Xaml::FrameworkElement const& element);

    private:
        struct Measure
        {
            double window = 0;
            double hostTop = 0;
            double frameTop = 0;
            double frameHeight = 0;
            double panelTop = 0;
            double panelHeight = 0;
            double insetTop() const { return panelTop - frameTop; }
            double insetBottom() const { return frameTop + frameHeight - (panelTop + panelHeight); }
            double gapTop() const { return panelTop; }
            double gapBottom() const { return window - (panelTop + panelHeight); }
        };

        StartMenuHeightHold() = default;
        void Attach(winrt::Windows::UI::Xaml::FrameworkElement const& frameRoot);
        std::optional<Measure> Take() const;
        void Update(const wchar_t* reason);
        void AfterNextLayout(void (StartMenuHeightHold::*step)());
        void OnVisible();
        void OnLaidOutVisible();
        void Verify();
        void ReassertState();

        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_frameRoot;
        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> m_panel;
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
        int m_corrections = 0;
        double m_gap = -1;
        double m_height = 0;
        double m_marginTop = 0;
        double m_originalMax = 0;
        winrt::Windows::UI::Xaml::Thickness m_originalMargin{};
    };
}
