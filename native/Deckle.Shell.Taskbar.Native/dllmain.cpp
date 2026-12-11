#include "pch.h"
#include "engine.h"

// DllMain runs under the loader lock: starting threads, taking locks or calling COM there can deadlock the process
BOOL WINAPI DllMain(HINSTANCE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(module);
        deckle::engine::SetModule(module);
    }
    return TRUE;
}

extern "C" int __stdcall DeckleTaskbarNativeVersion()
{
    return 100;
}

