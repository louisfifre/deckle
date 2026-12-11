#include "pch.h"
#include "engine.h"

// Injection route adapted from TranslucentTB, GPL-3.0, https://github.com/TranslucentTB/TranslucentTB. See NOTICE.md.
extern "C" LRESULT CALLBACK DeckleTaskbarHookProc(int code, WPARAM wParam, LPARAM lParam)
{
    if (code == HC_ACTION)
    {
        const auto* message = reinterpret_cast<const CWPSTRUCT*>(lParam);
        if (message->message == deckle::engine::InjectMessage())
        {
            deckle::engine::Start();
        }
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

extern "C" LRESULT CALLBACK DeckleTaskbarGetMessageProc(int code, WPARAM wParam, LPARAM lParam)
{
    if (code == HC_ACTION)
    {
        const auto* message = reinterpret_cast<const MSG*>(lParam);
        if (message->message == deckle::engine::InjectMessage())
        {
            deckle::engine::Start();
        }
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

extern "C" HRESULT __stdcall DllCanUnloadNow()
{
    return winrt::get_module_lock() ? S_FALSE : S_OK;
}

