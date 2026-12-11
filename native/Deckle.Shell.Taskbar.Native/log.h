#pragma once

namespace deckle
{
    enum class LogLevel
    {
        Verbose,
        Info,
        Warning,
        Error,
    };

    struct LogField
    {
        std::wstring key;
        std::wstring value;
    };

    void Log(LogLevel level, std::wstring_view event, std::wstring_view message,
             std::initializer_list<LogField> fields = {});
}
