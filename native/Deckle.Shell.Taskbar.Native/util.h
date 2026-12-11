#pragma once

namespace deckle::util
{
    std::string ToUtf8(std::wstring_view text);
    std::wstring FromUtf8(std::string_view text);

    std::wstring PipeName(HMODULE module);

    inline constexpr wchar_t InstanceFileName[] = L"Deckle.Shell.Taskbar.Native.instance";

    std::wstring ModulePath(HMODULE module);

    std::wstring XamlModules();

    std::wstring ProcessImagePath();

    std::wstring HandleText(uint64_t value);
}

