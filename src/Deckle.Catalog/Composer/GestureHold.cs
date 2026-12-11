namespace Deckle.Catalog;

public sealed class GestureHold
{
    private bool _holding;
    private double? _pending;

    public void Begin()
    {
        _holding = true;
        _pending = null;
    }

    public bool Offer(double value)
    {
        if (!_holding) return true;
        _pending = value;
        return false;
    }

    public double? End()
    {
        _holding = false;
        double? pending = _pending;
        _pending = null;
        return pending;
    }
}
