#pragma once

namespace deckle::engine
{
    void SetModule(HMODULE module);
    HMODULE Module();

    UINT InjectMessage();

    void Start();

    void RequestStop(std::wstring_view reason);

    bool IsStopping();
}
