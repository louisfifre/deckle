using System;

namespace Deckle.Catalog;

public sealed record AxisLimit(double Minimum, double Maximum, double Step)
{
    public double Apply(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return Minimum;
        double snapped = Step > 0 ? Math.Round(value / Step, MidpointRounding.AwayFromZero) * Step : value;
        snapped = MagnitudeGrain.Snap(snapped, MagnitudeGrain.DecimalsFor(Step));
        return Math.Clamp(snapped, Minimum, Maximum);
    }
}

public sealed record CurveEndpointLimits(
    AxisLimit? OriginX = null,
    AxisLimit? OriginY = null,
    AxisLimit? EndX = null,
    AxisLimit? EndY = null)
{
    public bool OriginMovable => OriginX is not null || OriginY is not null;
    public bool EndMovable => EndX is not null || EndY is not null;

    public CurveFrame MoveOrigin(CurveFrame frame, double x, double y)
    {
        double nx = OriginX?.Apply(x) ?? frame.OriginX;
        double ny = OriginY?.Apply(y) ?? frame.OriginY;
        if (OriginX is not null)
        {
            double gap = OriginX.Step > 0 ? OriginX.Step : 0;
            nx = frame.EndX >= frame.OriginX
                ? Math.Min(nx, frame.EndX - gap)
                : Math.Max(nx, frame.EndX + gap);
        }
        if (OriginY is not null)
            ny = frame.OriginY >= frame.EndY ? Math.Max(ny, frame.EndY) : Math.Min(ny, frame.EndY);
        return frame with { OriginX = nx, OriginY = ny };
    }

    public CurveFrame MoveEnd(CurveFrame frame, double x, double y)
    {
        double nx = EndX?.Apply(x) ?? frame.EndX;
        double ny = EndY?.Apply(y) ?? frame.EndY;
        if (EndX is not null)
        {
            double gap = EndX.Step > 0 ? EndX.Step : 0;
            nx = frame.EndX >= frame.OriginX
                ? Math.Max(nx, frame.OriginX + gap)
                : Math.Min(nx, frame.OriginX - gap);
        }
        if (EndY is not null)
            ny = frame.OriginY >= frame.EndY ? Math.Min(ny, frame.OriginY) : Math.Max(ny, frame.OriginY);
        return frame with { EndX = nx, EndY = ny };
    }

    public CurveFrame NudgeOrigin(CurveFrame frame, int dx, int dy)
        => MoveOrigin(frame, frame.OriginX + dx * (OriginX?.Step ?? 0), frame.OriginY + dy * (OriginY?.Step ?? 0));

    public CurveFrame NudgeEnd(CurveFrame frame, int dx, int dy)
        => MoveEnd(frame, frame.EndX + dx * (EndX?.Step ?? 0), frame.EndY + dy * (EndY?.Step ?? 0));
}
