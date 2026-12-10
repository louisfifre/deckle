#pragma once

namespace deckle::engine
{
    // The module handle DllMain received, for the code that must name this DLL
    // (its path for the XAML Diagnostics TAP, its handle for FreeLibrary).
    void SetModule(HMODULE module);
    HMODULE Module();

    // The registered window message the hook procedure listens for. Deckle
    // sends it to Shell_TrayWnd while its hook is installed. Its wParam is the
    // ElementSource Deckle asks for.
    UINT InjectMessage();

    // Where the engine gets the elements its rules apply to. Deckle chooses it
    // for the process and says it with the inject message.
    enum class ElementSource : WPARAM
    {
        // XAML Diagnostics report every element of every tree as it is added:
        // the taskbar and the Start menu, whose rules target elements deep in
        // trees that are rebuilt at any time.
        TreeWatcher = 0,

        // The engine reads the top of each window from its content, and XAML
        // Diagnostics never enter the process (xamldiag/window_roots.h says
        // why): an app of Windows, whose rules target the page that fills it.
        WindowRoots = 1,
    };

    // Starts the engine inside explorer.exe: pins this DLL, claims the process
    // (residency.h), then starts the worker thread that owns the channel to
    // Deckle. When another copy already holds the process, wakes it for this
    // copy's Deckle or tells that Deckle it is refused, and never touches XAML.
    // Called from the hook procedure, on explorer's own thread, once per
    // injection; a later call on the same copy wakes it when it is parked, and
    // keeps the source of its first start.
    void Start(ElementSource source);

    // Asks the worker to end the session: it restores everything, then parks
    // (or unloads, while XAML Diagnostics never answered). Any thread.
    void RequestStop(std::wstring_view reason);

    bool IsStopping();
}
