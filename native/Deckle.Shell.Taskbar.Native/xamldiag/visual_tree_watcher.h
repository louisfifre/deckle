#pragma once

namespace deckle::xamldiag
{
    // The first Advise replays the whole live tree as Add events, parents before children (inferred, undocumented).
    struct VisualTreeWatcher : winrt::implements<VisualTreeWatcher, IVisualTreeServiceCallback2, winrt::non_agile>
    {
        explicit VisualTreeWatcher(winrt::com_ptr<IUnknown> site);
        ~VisualTreeWatcher();

        VisualTreeWatcher(const VisualTreeWatcher&) = delete;
        VisualTreeWatcher& operator=(const VisualTreeWatcher&) = delete;

        // AdviseVisualTreeChange hangs when called from the UI thread (it waits for that thread), so call it from another thread.
        void Advise();

        void Unadvise();

    private:
        HRESULT STDMETHODCALLTYPE OnVisualTreeChange(ParentChildRelation relation, VisualElement element, VisualMutationType mutationType) override;
        HRESULT STDMETHODCALLTYPE OnElementStateChanged(InstanceHandle element, VisualElementState elementState, LPCWSTR context) noexcept override;

        void QueueRelease(InstanceHandle handle);
        void FlushReleasesIfQuiet();

        winrt::com_ptr<IXamlDiagnostics> m_diagnostics;
        winrt::com_ptr<IUnknown> m_testHooks;
        std::mutex m_releaseLock;
        std::vector<InstanceHandle> m_pendingRelease;
        std::chrono::steady_clock::time_point m_lastCallback{};
        std::thread m_adviseThread;
        std::atomic<bool> m_adviseCalled{false};
        std::atomic<bool> m_stopped{false};
    };

    void AttachWatcher(winrt::com_ptr<IUnknown> site);
    void DetachWatcher();
}


