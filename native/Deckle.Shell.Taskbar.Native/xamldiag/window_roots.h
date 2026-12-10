#pragma once

namespace deckle::windowroots
{
    // The engine's source of elements in an app of Windows: the top of each
    // window's tree, read from the window's content.
    //
    // Why not XAML Diagnostics there. With a diagnostics connection advised in
    // it, Windows' Settings app fails fast (Windows.UI.Xaml.dll, 0xc000027b,
    // E_INVALIDARG) when it opens Personalisation > Background: while the
    // template of a SplitView loads, XAML refuses to give a Grid to the Border
    // that binds it, because the Grid is already associated elsewhere
    // (CDependencyObject::VerifyCanAssociate). Seen on build 26100.9818 on
    // 2026-12-10: every time the page opened with the connection advised,
    // eight times, the engine's callback returning at once included, and never
    // without it. Why the connection has that effect is not known. The
    // diagnostics also report every element the app ever adds, thousands in
    // Settings, for rules that only target the page filling the window.
    //
    // How. A thread of the engine asks each view of the app, on the view's own
    // dispatcher, to read the first elements under Window.Current.Content,
    // breadth first, and hands them to the rule engine as the tree watcher
    // would. It looks often while the app starts, then seldom: the rule engine
    // already holds what it was given, so a later look only finds a window or
    // a page that came since.
    void Start();

    // Ends the looks. The elements already handed over stay with the rule
    // engine. The worker thread.
    void Stop();
}
