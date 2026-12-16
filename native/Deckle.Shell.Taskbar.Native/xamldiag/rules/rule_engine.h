#pragma once

#include "rule_document.h"

namespace deckle::rules
{
    // A XAML element may only be touched, and released, on the UI thread that owns it; explorer runs several
    class Engine
    {
    public:
        static Engine& Instance();

        void OnElementAdded(winrt::Windows::UI::Xaml::FrameworkElement const& element);

        void Apply(SettingsDocument document);

        size_t Park();

        size_t Shutdown();

        void DumpTrees();

    private:
        Engine();
        struct Impl;
        Impl* m_impl;
    };
}
