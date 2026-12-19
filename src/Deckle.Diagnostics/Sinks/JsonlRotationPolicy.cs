using System;

namespace Deckle.Diagnostics;

public sealed class JsonlRotationPolicy
{
    private readonly Func<int?> _maxArchives;

    public int MaxLines { get; }

    public int? MaxArchives
    {
        get
        {
            int? cap;
            try { cap = _maxArchives(); }
            catch { return null; }
            return cap is < 1 ? 1 : cap;
        }
    }

    public JsonlRotationPolicy(int maxLines, int? maxArchives = null)
    {
        if (maxLines <= 0) throw new ArgumentOutOfRangeException(nameof(maxLines));
        if (maxArchives is < 1) throw new ArgumentOutOfRangeException(nameof(maxArchives));
        MaxLines = maxLines;
        _maxArchives = () => maxArchives;
    }

    public JsonlRotationPolicy(int maxLines, Func<int?> maxArchives)
    {
        if (maxLines <= 0) throw new ArgumentOutOfRangeException(nameof(maxLines));
        MaxLines = maxLines;
        _maxArchives = maxArchives ?? throw new ArgumentNullException(nameof(maxArchives));
    }
}
