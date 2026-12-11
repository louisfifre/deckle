using System;
using Windows.Globalization.NumberFormatting;

namespace Deckle.Catalog;

public sealed partial class SentinelNumberFormatter : INumberFormatter2, INumberParser
{
    private readonly DecimalFormatter _inner;
    private readonly double _sentinel;
    private readonly string _word;

    public SentinelNumberFormatter(DecimalFormatter inner, double sentinel, string word)
    {
        _inner = inner;
        _sentinel = sentinel;
        _word = word;
    }

    public string FormatDouble(double value) => value == _sentinel ? _word : _inner.FormatDouble(value);

    public string FormatInt(long value) => value == _sentinel ? _word : _inner.FormatInt(value);

    public string FormatUInt(ulong value) => value == _sentinel ? _word : _inner.FormatUInt(value);

    public double? ParseDouble(string text) => IsWord(text) ? _sentinel : _inner.ParseDouble(text);

    public long? ParseInt(string text) => IsWord(text) ? (long)_sentinel : _inner.ParseInt(text);

    public ulong? ParseUInt(string text)
        => IsWord(text) && _sentinel >= 0 ? (ulong)_sentinel : _inner.ParseUInt(text);

    private bool IsWord(string? text)
        => text is not null && string.Equals(text.Trim(), _word, StringComparison.CurrentCultureIgnoreCase);
}
