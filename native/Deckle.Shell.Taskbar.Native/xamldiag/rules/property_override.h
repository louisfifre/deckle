#pragma once

#include <chrono>

namespace deckle::rules
{
    class OverrideCounters
    {
    public:
        std::atomic<uint32_t> matched{ 0 };
        std::atomic<uint32_t> active{ 0 };
        std::atomic<uint32_t> reasserted{ 0 };
        std::atomic<uint32_t> contested{ 0 };
        std::atomic<uint32_t> failed{ 0 };

        void SetError(std::wstring text);
        std::wstring Error() const;

    private:
        mutable std::mutex m_lock;
        std::wstring m_error;
    };

    // Explorer rewrites properties (e.g. tray icon height) on each layout, so overrides must be watched and reapplied
    class PropertyOverride : public std::enable_shared_from_this<PropertyOverride>
    {
    public:
        using ValueSource = std::function<winrt::Windows::Foundation::IInspectable()>;

        static constexpr uint32_t kMaxReassertsPerSecond = 20;

        PropertyOverride(winrt::Windows::UI::Xaml::DependencyObject const& target,
                         winrt::Windows::UI::Xaml::DependencyProperty const& property,
                         ValueSource source,
                         std::shared_ptr<OverrideCounters> counters,
                         bool followForeignWrites = false);
        PropertyOverride(const PropertyOverride&) = delete;
        PropertyOverride& operator=(const PropertyOverride&) = delete;
        ~PropertyOverride();

        bool Apply();

        void Refresh();

        void Restore();

        bool IsActive() const { return m_active; }

        std::wstring OriginalText() const;

        bool IsTargetGone() const;

    private:
        void OnChanged();
        void Set(winrt::Windows::UI::Xaml::DependencyObject const& target);

        winrt::weak_ref<winrt::Windows::UI::Xaml::DependencyObject> m_target;
        winrt::Windows::UI::Xaml::DependencyProperty m_property;
        ValueSource m_source;
        std::shared_ptr<OverrideCounters> m_counters;
        bool m_followForeignWrites;

        bool m_active = false;
        bool m_setting = false;
        int64_t m_token = 0;
        winrt::Windows::Foundation::IInspectable m_original{ nullptr };
        winrt::Windows::Foundation::IInspectable m_ours{ nullptr };
        std::chrono::steady_clock::time_point m_windowStart{};
        uint32_t m_windowCount = 0;
        bool m_windowContested = false;
    };

    bool SameValue(winrt::Windows::Foundation::IInspectable const& a, winrt::Windows::Foundation::IInspectable const& b);
}
