#include "pch.h"
#include "visual_tree_watcher.h"
#include "composition_diag_guard.h"
#include "element_properties.h"
#include "rules/rule_engine.h"
#include "../log.h"
#include "../engine.h"
#include "../util.h"

// Adapted from TranslucentTB's ExplorerTAP and Windhawk's windows-11-taskbar-styler mod, GPLv3, https://github.com/TranslucentTB/TranslucentTB

namespace
{
    namespace wf = winrt::Windows::Foundation;

    constexpr GUID IID_IXamlDiagnosticsTestHooks =
        { 0x735941a2, 0x3ee3, 0x495a, { 0x8d, 0xa9, 0x97, 0x26, 0x27, 0x00, 0x30, 0x75 } };

    struct IXamlDiagnosticsTestHooks : IUnknown
    {
        virtual HRESULT STDMETHODCALLTYPE UnregisterInstance(InstanceHandle handle) = 0;
        virtual HRESULT STDMETHODCALLTYPE TryGetDispatcherQueueForObject(InstanceHandle handle, void** dispatcherQueue) = 0;
    };

    struct Bstr
    {
        BSTR value;
        explicit Bstr(BSTR v) : value(v) {}
        ~Bstr() { SysFreeString(value); }
        Bstr(const Bstr&) = delete;
        Bstr& operator=(const Bstr&) = delete;
        std::wstring Text() const { return value ? std::wstring(value, SysStringLen(value)) : std::wstring(); }
    };

    std::mutex g_watcherLock;
    winrt::com_ptr<deckle::xamldiag::VisualTreeWatcher> g_watcher;
}

namespace deckle::xamldiag
{
    VisualTreeWatcher::VisualTreeWatcher(winrt::com_ptr<IUnknown> site)
        : m_diagnostics(site.as<IXamlDiagnostics>())
    {
        HRESULT hr = m_diagnostics->QueryInterface(IID_IXamlDiagnosticsTestHooks, m_testHooks.put_void());
        if (FAILED(hr))
        {
            Log(LogLevel::Warning, L"test_hooks_missing",
                L"The XAML diagnostics do not offer IXamlDiagnosticsTestHooks, so elements stay referenced",
                { { L"hr", util::HandleText(static_cast<uint32_t>(hr)) } });
        }
    }

    VisualTreeWatcher::~VisualTreeWatcher()
    {
        if (m_adviseThread.joinable()) m_adviseThread.detach();
    }

    void VisualTreeWatcher::Advise()
    {
        m_adviseThread = std::thread([self = get_strong()]
        {
            const bool guarded = CompositionDiagGuard::Install();
            HRESULT hr;
            {
                CompositionDiagGuard::Scope scope;
                self->m_adviseCalled = true;
                hr = self->m_diagnostics.as<IVisualTreeService3>()->AdviseVisualTreeChange(self.get());
            }
            if (CompositionDiagGuard::Answered())
            {
                Log(LogLevel::Info, L"composition_diag_disabled",
                    L"The XAML composition diagnostics are off in this process");
            }
            else
            {
                Log(LogLevel::Warning, L"composition_diag_active",
                    L"The XAML composition diagnostics may still be on in this process",
                    { { L"guard_installed", guarded ? L"true" : L"false" } });
            }
            if (FAILED(hr))
            {
                Log(LogLevel::Error, L"advise_failed", L"AdviseVisualTreeChange failed",
                    { { L"hr", util::HandleText(static_cast<uint32_t>(hr)) } });
                return;
            }
            Log(LogLevel::Info, L"advised", L"Listening to the XAML visual tree");
        });
    }

    void VisualTreeWatcher::Unadvise()
    {
        m_stopped = true;
        if (m_adviseThread.joinable()) m_adviseThread.join();

        // Unadvise even when Advise fails: it can return E_UNEXPECTED after registering callbacks, which pins the DLL.
        if (!m_adviseCalled.exchange(false)) return;

        HRESULT hr = m_diagnostics.as<IVisualTreeService3>()->UnadviseVisualTreeChange(this);
        if (FAILED(hr))
        {
            Log(LogLevel::Warning, L"unadvise_failed", L"UnadviseVisualTreeChange failed",
                { { L"hr", util::HandleText(static_cast<uint32_t>(hr)) } });
        }
        else
        {
            Log(LogLevel::Info, L"unadvised", L"Stopped listening to the XAML visual tree");
        }
    }

    // Diagnostics cannot resolve a child handle after its parent is released (ERROR_NOT_FOUND); parents are reported first.
    void VisualTreeWatcher::QueueRelease(InstanceHandle handle)
    {
        if (!m_testHooks) return;
        std::lock_guard guard(m_releaseLock);
        m_pendingRelease.push_back(handle);
    }

    void VisualTreeWatcher::FlushReleasesIfQuiet()
    {
        const auto now = std::chrono::steady_clock::now();
        std::vector<InstanceHandle> pending;
        {
            std::lock_guard guard(m_releaseLock);
            bool quiet = now - m_lastCallback > std::chrono::milliseconds(750);
            m_lastCallback = now;
            if (!quiet || m_pendingRelease.empty()) return;
            pending.swap(m_pendingRelease);
        }

        auto hooks = static_cast<IXamlDiagnosticsTestHooks*>(m_testHooks.get());
        for (InstanceHandle handle : pending)
        {
            hooks->UnregisterInstance(handle);
        }
        Log(LogLevel::Verbose, L"references_released", L"Released the diagnostics references of reported elements",
            { { L"count", std::to_wstring(pending.size()) } });
    }

    HRESULT VisualTreeWatcher::OnVisualTreeChange(ParentChildRelation relation, VisualElement element, VisualMutationType mutationType)
    {
        Bstr fileName(element.SrcInfo.FileName);
        Bstr hash(element.SrcInfo.Hash);
        Bstr name(element.Name);
        Bstr type(element.Type);

        try
        {
            if (m_stopped) return S_OK;
            FlushReleasesIfQuiet();

            if (mutationType == Add)
            {
                std::wstring props;
                try
                {
                    wf::IInspectable instance{ nullptr };
                    HRESULT hr = m_diagnostics->GetIInspectableFromHandle(
                        element.Handle, reinterpret_cast<::IInspectable**>(winrt::put_abi(instance)));
                    if (FAILED(hr) || !instance)
                    {
                        props = L"!inspectable:" + util::HandleText(static_cast<uint32_t>(hr));
                    }
                    else
                    {
                        props = DescribeElement(instance);

                        if (auto framework = instance.try_as<winrt::Windows::UI::Xaml::FrameworkElement>())
                        {
                            try { rules::Engine::Instance().OnElementAdded(framework); }
                            catch (winrt::hresult_error const& error)
                            {
                                Log(LogLevel::Warning, L"engine_add_failed", L"The rule engine could not take an element",
                                    { { L"hr", util::HandleText(static_cast<uint32_t>(error.code().value)) }, { L"type", type.Text() } });
                            }
                        }
                    }
                }
                catch (winrt::hresult_error const& error)
                {
                    props = L"!throw:" + util::HandleText(static_cast<uint32_t>(error.code().value));
                }
                catch (...) { props = L"!throw"; }

                QueueRelease(element.Handle);

                Log(LogLevel::Verbose, L"visual_add", L"Element added to the visual tree",
                    {
                        { L"h", util::HandleText(element.Handle) },
                        { L"p", util::HandleText(relation.Parent) },
                        { L"i", std::to_wstring(relation.ChildIndex) },
                        { L"type", type.Text() },
                        { L"name", name.Text() },
                        { L"props", props },
                        { L"tid", std::to_wstring(GetCurrentThreadId()) },
                    });
            }
            else
            {
                QueueRelease(element.Handle);
                Log(LogLevel::Verbose, L"visual_remove", L"Element removed from the visual tree",
                    { { L"h", util::HandleText(element.Handle) } });
            }
        }
        catch (...) {}

        return S_OK;
    }

    HRESULT VisualTreeWatcher::OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) noexcept
    {
        return S_OK;
    }

    void AttachWatcher(winrt::com_ptr<IUnknown> site)
    {
        winrt::com_ptr<VisualTreeWatcher> previous;
        auto watcher = winrt::make_self<VisualTreeWatcher>(site);
        {
            std::lock_guard guard(g_watcherLock);
            previous = std::move(g_watcher);
            g_watcher = watcher;
        }
        if (previous) previous->Unadvise();
        watcher->Advise();
    }

    void DetachWatcher()
    {
        winrt::com_ptr<VisualTreeWatcher> previous;
        {
            std::lock_guard guard(g_watcherLock);
            previous = std::move(g_watcher);
        }
        if (previous) previous->Unadvise();
    }
}



