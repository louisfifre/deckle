using System;

namespace Deckle.Catalog;

public sealed record CurvePoints(double X1, double Y1, double X2, double Y2);

public sealed record CurveFrame(
    double OriginX,
    double OriginY,
    double EndX,
    double EndY,
    double XMax,
    double YMax,
    bool Axes = false,
    string XUnit = "",
    string YUnit = "")
{
    public static readonly CurveFrame Unit = new(0, 0, 1, 1, 1, 1);

    public double DataX(double u) => OriginX + u * (EndX - OriginX);
    public double DataY(double v) => OriginY + v * (EndY - OriginY);

    public double UnitU(double x) => EndX == OriginX ? 0 : (x - OriginX) / (EndX - OriginX);
    public double UnitV(double y) => EndY == OriginY ? 0 : (y - OriginY) / (EndY - OriginY);

    public double Sample(CubicBezier curve, double x)
    {
        double u = UnitU(x);
        if (EndX >= OriginX ? x <= OriginX : x >= OriginX) return OriginY;
        if (EndX >= OriginX ? x >= EndX : x <= EndX) return EndY;
        return DataY(curve.Solve(u));
    }
}

public readonly struct CubicBezier
{
    private readonly double _ax, _bx, _cx;
    private readonly double _ay, _by, _cy;

    public CubicBezier(double x1, double y1, double x2, double y2)
    {
        x1 = Clean(x1, 0.42, clamp: true);
        x2 = Clean(x2, 0.58, clamp: true);
        y1 = Clean(y1, 0.0, clamp: false);
        y2 = Clean(y2, 1.0, clamp: false);

        _cx = 3.0 * x1;
        _bx = 3.0 * (x2 - x1) - _cx;
        _ax = 1.0 - _cx - _bx;

        _cy = 3.0 * y1;
        _by = 3.0 * (y2 - y1) - _cy;
        _ay = 1.0 - _cy - _by;
    }

    public CubicBezier(CurvePoints p) : this(p.X1, p.Y1, p.X2, p.Y2) { }

    private double SampleX(double t) => ((_ax * t + _bx) * t + _cx) * t;
    private double SampleY(double t) => ((_ay * t + _by) * t + _cy) * t;
    private double SampleDerivativeX(double t) => (3.0 * _ax * t + 2.0 * _bx) * t + _cx;

    public double Solve(double x, double epsilon = 1e-6)
        => SampleY(SolveForT(Math.Clamp(x, 0.0, 1.0), epsilon));

    private double SolveForT(double x, double epsilon)
    {
        double t = x;
        for (int i = 0; i < 8; i++)
        {
            double dx = SampleX(t) - x;
            if (Math.Abs(dx) < epsilon) return t;
            double d = SampleDerivativeX(t);
            if (Math.Abs(d) < 1e-6) break;
            t -= dx / d;
        }

        double t0 = 0.0, t1 = 1.0;
        t = x;
        if (t < t0) return t0;
        if (t > t1) return t1;
        while (t0 < t1)
        {
            double xt = SampleX(t);
            if (Math.Abs(xt - x) < epsilon) return t;
            if (x > xt) t0 = t; else t1 = t;
            t = (t1 - t0) * 0.5 + t0;
        }
        return t;
    }

    private static double Clean(double v, double fallback, bool clamp)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
        return clamp ? Math.Clamp(v, 0.0, 1.0) : v;
    }
}
