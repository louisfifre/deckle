#include "pch.h"
#include "tap_connection.h"
#include "tap_site.h"
#include "../engine.h"
#include "../log.h"
#include "../util.h"

// Adapted from TranslucentTB's ExplorerTAP and Windhawk's windows-11-taskbar-styler mod, GPLv3

namespace
{
    using InitializeXamlDiagnosticsExFn = decltype(&InitializeXamlDiagnosticsEx);

    std::atomic<bool> g_answered{ false };
}

namespace deckle::xamldiag
{
    bool DiagnosticsAnswered() { return g_answered.load(); }

    HRESULT ConnectToXamlDiagnostics()
    {
        if (g_answered) return S_FALSE;

        const std::wstring location = util::ModulePath(engine::Module());
        if (location.empty()) return HRESULT_FROM_WIN32(GetLastError());

        HMODULE xaml = LoadLibraryExW(L"Windows.UI.Xaml.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!xaml) return HRESULT_FROM_WIN32(GetLastError());

        auto initialize = reinterpret_cast<InitializeXamlDiagnosticsExFn>(
            GetProcAddress(xaml, "InitializeXamlDiagnosticsEx"));
        if (!initialize) return HRESULT_FROM_WIN32(GetLastError());

        // Try VisualDiagConnection1, 2, ... until not ERROR_NOT_FOUND; XAML Diagnostics inits once per thread, so use a new thread.
        HRESULT hr = HRESULT_FROM_WIN32(ERROR_NOT_FOUND);
        const DWORD processId = GetCurrentProcessId();
        for (int attempt = 1; attempt <= 10000; ++attempt)
        {
            if (engine::IsStopping()) return E_ABORT;

            const std::wstring connection = L"VisualDiagConnection" + std::to_wstring(attempt);
            std::thread([&]
            {
                hr = initialize(connection.c_str(), processId, nullptr, location.c_str(),
                                CLSID_DeckleTaskbarTap, nullptr);
            }).join();

            if (hr != HRESULT_FROM_WIN32(ERROR_NOT_FOUND))
            {
                g_answered = true;
                deckle::Log(SUCCEEDED(hr) ? deckle::LogLevel::Info : deckle::LogLevel::Warning,
                            L"tap_connection", L"XAML Diagnostics answered",
                            { { L"connection", connection }, { L"hr", util::HandleText(static_cast<uint32_t>(hr)) } });
                return hr;
            }
        }
        return hr;
    }
}
