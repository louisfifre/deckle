#pragma once

#include <initializer_list>

namespace deckle::patches
{
    struct CodeRange
    {
        uintptr_t begin = 0;
        uintptr_t end = 0;
    };

    bool WriteCode(uint8_t* address, uint8_t const* bytes, size_t length, std::initializer_list<CodeRange> busy = {});

    CodeRange OwnImage();
}
