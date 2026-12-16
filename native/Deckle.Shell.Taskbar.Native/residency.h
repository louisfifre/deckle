#pragma once

namespace deckle::residency
{
    // A second InitializeXamlDiagnosticsEx per process crashes explorer: XamlDiagnostics teardown is process-wide
    enum class Claim
    {
        Owner,
        HandedOver,
        Busy,
    };

    Claim ClaimOrHandOver(std::wstring const& pipe);

    bool HandOverToSelf(std::wstring const& pipe);

    bool CanBeWoken();

    void MarkParked();

    std::wstring WaitForHandOver();

    void Release();
}
