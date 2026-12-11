#include "pch.h"
#include "residency.h"

namespace
{
    struct Block
    {
        volatile LONG state;
        wchar_t pipe[256];
    };

    enum : LONG
    {
        Serving = 0,
        Parked = 1,
        Writing = 2,
        Requested = 3,
    };

    HANDLE g_mapping = nullptr;
    Block* g_block = nullptr;
    HANDLE g_wake = nullptr;

    std::wstring NameFor(std::wstring_view kind)
    {
        return L"Local\\Deckle.Taskbar." + std::wstring(kind) + L"." + std::to_wstring(GetCurrentProcessId());
    }

    bool HandOver(Block* block, std::wstring const& pipe)
    {
        if (InterlockedCompareExchange(&block->state, Writing, Parked) != Parked) return false;
        wcsncpy_s(block->pipe, pipe.c_str(), _TRUNCATE);
        InterlockedExchange(&block->state, Requested);

        HANDLE wake = OpenEventW(EVENT_MODIFY_STATE, FALSE, NameFor(L"Wake").c_str());
        if (wake)
        {
            SetEvent(wake);
            CloseHandle(wake);
        }
        return true;
    }
}

namespace deckle::residency
{
    Claim ClaimOrHandOver(std::wstring const& pipe)
    {
        HANDLE mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, nullptr, PAGE_READWRITE, 0, sizeof(Block),
                                            NameFor(L"Engine").c_str());
        const DWORD error = GetLastError();

        if (!mapping) return Claim::Owner;

        auto* block = static_cast<Block*>(MapViewOfFile(mapping, FILE_MAP_ALL_ACCESS, 0, 0, sizeof(Block)));
        if (error != ERROR_ALREADY_EXISTS)
        {
            if (!block)
            {
                CloseHandle(mapping);
                return Claim::Owner;
            }
            g_mapping = mapping;
            g_block = block;
            g_wake = CreateEventW(nullptr, FALSE, FALSE, NameFor(L"Wake").c_str());
            return Claim::Owner;
        }

        Claim result = block && HandOver(block, pipe) ? Claim::HandedOver : Claim::Busy;
        if (block) UnmapViewOfFile(block);
        CloseHandle(mapping);
        return result;
    }

    bool HandOverToSelf(std::wstring const& pipe)
    {
        return g_block && HandOver(g_block, pipe);
    }

    bool CanBeWoken()
    {
        return g_block && g_wake;
    }

    void MarkParked()
    {
        if (g_block) InterlockedExchange(&g_block->state, Parked);
    }

    std::wstring WaitForHandOver()
    {
        if (!CanBeWoken())
        {
            for (;;) Sleep(INFINITE);
        }

        for (;;)
        {
            WaitForSingleObject(g_wake, INFINITE);
            if (g_block->state != Requested) continue;
            std::wstring pipe(g_block->pipe);
            InterlockedExchange(&g_block->state, Serving);
            return pipe;
        }
    }

    void Release()
    {
        if (g_block) UnmapViewOfFile(g_block);
        if (g_mapping) CloseHandle(g_mapping);
        if (g_wake) CloseHandle(g_wake);
        g_block = nullptr;
        g_mapping = nullptr;
        g_wake = nullptr;
    }
}
