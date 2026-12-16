#pragma once

#include <functional>

namespace deckle
{
    class Channel
    {
    public:
        enum class EndReason
        {
            Stop,
            Disconnected,
            Cancelled,
        };

        static Channel& Instance();

        void Post(std::string line);

        void SetAccepting(bool accepting);

        bool Connect(std::wstring const& name, std::chrono::milliseconds timeout, HANDLE cancelEvent);

        EndReason Pump(HANDLE cancelEvent, const std::function<bool(std::string_view)>& onLine);

        void Flush(std::chrono::milliseconds timeout);

        void Close();

    private:
        Channel();
        ~Channel();

        bool DrainQueue();
        bool WriteAll(const std::string& line);

        static constexpr size_t MaxQueued = 20000;

        std::mutex m_lock;
        std::deque<std::string> m_queue;
        size_t m_dropped = 0;
        bool m_accepting = true;

        HANDLE m_pipe = INVALID_HANDLE_VALUE;
        HANDLE m_queueEvent = nullptr;
        HANDLE m_readEvent = nullptr;
        HANDLE m_writeEvent = nullptr;
    };
}
