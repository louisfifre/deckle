#include "pch.h"
#include "window_roots.h"
#include "rules/rule_engine.h"
#include "../log.h"
#include "../util.h"

#include <winrt/Windows.ApplicationModel.Core.h>

using namespace std::chrono_literals;

namespace
{
    namespace wac = winrt::Windows::ApplicationModel::Core;
    namespace wuc = winrt::Windows::UI::Core;
    namespace wux = winrt::Windows::UI::Xaml;
    namespace wuxm = winrt::Windows::UI::Xaml::Media;

    // The page that fills a window sits a few elements under its content; the
    // count bounds what one look costs the app's UI thread.
    constexpr size_t kElementsPerWindow = 64;

    // An app builds its first page in its first seconds: the looks are close
    // together for that long, then far apart.
    constexpr auto kStartSpan = 10s;
    constexpr DWORD kStartPauseMs = 250;
    constexpr DWORD kLaterPauseMs = 2000;

    std::mutex g_lock;
    std::thread g_thread;
    HANDLE g_stop = nullptr;

    // On a view's UI thread.
    void ReadCurrentWindow()
    {
        auto window = wux::Window::Current();
        if (!window) return;

        std::deque<wux::DependencyObject> queue;
        if (auto content = window.Content()) queue.push_back(content);

        for (size_t read = 0; read < kElementsPerWindow && !queue.empty(); ++read)
        {
            auto current = queue.front();
            queue.pop_front();

            if (auto element = current.try_as<wux::FrameworkElement>())
            {
                deckle::rules::Engine::Instance().OnElementAdded(element);
            }

            const int count = wuxm::VisualTreeHelper::GetChildrenCount(current);
            for (int i = 0; i < count; ++i) queue.push_back(wuxm::VisualTreeHelper::GetChild(current, i));
        }
    }

    void ReadEveryWindow()
    {
        for (auto const& view : wac::CoreApplication::Views())
        {
            view.Dispatcher().RunAsync(wuc::CoreDispatcherPriority::Low, []
            {
                try { ReadCurrentWindow(); } catch (...) {}
            });
        }
    }

    void Main(HANDLE stop)
    {
        winrt::init_apartment(winrt::apartment_type::multi_threaded);

        const auto started = std::chrono::steady_clock::now();
        bool failing = false;
        DWORD pause = 0;
        do
        {
            try
            {
                ReadEveryWindow();
                failing = false;
            }
            catch (winrt::hresult_error const& error)
            {
                // One line for the whole run of failures: an app with no view
                // yet, or one that is closing.
                if (!failing)
                {
                    deckle::Log(deckle::LogLevel::Warning, L"window_roots_unread", L"The app's windows could not be read; the engine keeps trying",
                                { { L"hr", deckle::util::HandleText(static_cast<uint32_t>(error.code().value)) } });
                }
                failing = true;
            }
            catch (...) {}

            pause = std::chrono::steady_clock::now() - started < kStartSpan ? kStartPauseMs : kLaterPauseMs;
        } while (WaitForSingleObject(stop, pause) == WAIT_TIMEOUT);
    }
}

namespace deckle::windowroots
{
    void Start()
    {
        std::lock_guard guard(g_lock);
        if (g_thread.joinable()) return;

        g_stop = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!g_stop)
        {
            Log(LogLevel::Error, L"window_roots_failed", L"The engine cannot read the app's windows, so no rule applies",
                { { L"error", std::to_wstring(GetLastError()) } });
            return;
        }
        g_thread = std::thread(Main, g_stop);
        Log(LogLevel::Info, L"window_roots", L"Reading the app's windows from their content, without XAML Diagnostics");
    }

    void Stop()
    {
        std::lock_guard guard(g_lock);
        if (!g_thread.joinable()) return;

        SetEvent(g_stop);
        g_thread.join();
        CloseHandle(g_stop);
        g_stop = nullptr;
    }
}
