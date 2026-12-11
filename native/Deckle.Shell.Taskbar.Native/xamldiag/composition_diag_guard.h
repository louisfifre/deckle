#pragma once

namespace deckle::xamldiag
{
    class CompositionDiagGuard
    {
    public:
        static bool Install();

        static bool Answered();

        class Scope
        {
        public:
            Scope();
            ~Scope();
            Scope(Scope const&) = delete;
            Scope& operator=(Scope const&) = delete;
        };
    };
}
