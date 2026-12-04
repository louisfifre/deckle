using System.Globalization;
using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public static class SvgPath
{
    private const double Steps = 64;

    public static IReadOnlyList<JsonObject> Parse(string d, double offsetX, double offsetY)
    {
        var segments = new List<JsonObject>();
        var at = 0;
        (double X, double Y) current = (0, 0), start = (0, 0);
        char? command = null;
        var any = false;

        double Number()
        {
            SkipSeparators();
            var begin = at;
            if (at < d.Length && d[at] is '+' or '-') at++;
            while (at < d.Length && char.IsAsciiDigit(d[at])) at++;
            if (at < d.Length && d[at] == '.') { at++; while (at < d.Length && char.IsAsciiDigit(d[at])) at++; }
            if (at < d.Length && d[at] is 'e' or 'E')
            {
                var mark = at++;
                if (at < d.Length && d[at] is '+' or '-') at++;
                if (at < d.Length && char.IsAsciiDigit(d[at])) while (at < d.Length && char.IsAsciiDigit(d[at])) at++;
                else at = mark;
            }
            return double.TryParse(d.AsSpan(begin, at - begin), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n)
                ? n
                : throw new ArgumentException($"the path d has no number at position {begin + 1}: write absolute commands M, L, C, Q, A and Z with their numbers.");
        }

        bool Flag()
        {
            SkipSeparators();
            if (at < d.Length && d[at] is '0' or '1') return d[at++] == '1';
            throw new ArgumentException($"the path d has an arc flag that is not 0 or 1 at position {at + 1}.");
        }

        void SkipSeparators()
        {
            while (at < d.Length && (char.IsWhiteSpace(d[at]) || d[at] == ',')) at++;
        }

        JsonObject Point(string name, double x, double y) => new()
        {
            ["command"] = name, ["params"] = new JsonObject { ["x"] = x + offsetX, ["y"] = y + offsetY },
        };

        void Curve(double c1x, double c1y, double c2x, double c2y, double x, double y) =>
            segments.Add(new JsonObject
            {
                ["command"] = "curve-to",
                ["params"] = new JsonObject
                {
                    ["x"] = x + offsetX, ["y"] = y + offsetY, ["c1x"] = c1x + offsetX, ["c1y"] = c1y + offsetY,
                    ["c2x"] = c2x + offsetX, ["c2y"] = c2y + offsetY,
                },
            });

        while (true)
        {
            SkipSeparators();
            if (at >= d.Length) break;
            if (char.IsLetter(d[at]))
            {
                command = d[at++];
                if (command is not ('M' or 'L' or 'C' or 'Q' or 'A' or 'Z'))
                    throw new ArgumentException($"the path d uses « {command} »: only the absolute commands M, L, C, Q, A and Z are known; write the others out in absolute form.");
                if (!any && command != 'M') throw new ArgumentException("the path d must begin with M.");
            }
            else if (command is null or 'Z') throw new ArgumentException($"the path d has a number with no command at position {at + 1}.");
            any = true;
            if (command is not ('M' or 'Z') && segments[^1]["command"]!.GetValue<string>() == "close-path")
                segments.Add(Point("move-to", current.X, current.Y));
            switch (command)
            {
                case 'Z':
                    segments.Add(new JsonObject { ["command"] = "close-path" });
                    current = start;
                    break;
                case 'M':
                {
                    var (x, y) = (Number(), Number());
                    segments.Add(Point("move-to", x, y));
                    current = start = (x, y);
                    command = 'L';
                    break;
                }
                case 'L':
                {
                    var (x, y) = (Number(), Number());
                    segments.Add(Point("line-to", x, y));
                    current = (x, y);
                    break;
                }
                case 'C':
                {
                    var (c1x, c1y, c2x, c2y, x, y) = (Number(), Number(), Number(), Number(), Number(), Number());
                    Curve(c1x, c1y, c2x, c2y, x, y);
                    current = (x, y);
                    break;
                }
                case 'Q':
                {
                    var (qx, qy, x, y) = (Number(), Number(), Number(), Number());
                    Curve(current.X + 2.0 / 3 * (qx - current.X), current.Y + 2.0 / 3 * (qy - current.Y),
                        x + 2.0 / 3 * (qx - x), y + 2.0 / 3 * (qy - y), x, y);
                    current = (x, y);
                    break;
                }
                default:
                {
                    var (rx, ry, rotation) = (Number(), Number(), Number());
                    var (large, sweep) = (Flag(), Flag());
                    var (x, y) = (Number(), Number());
                    foreach (var (c1x, c1y, c2x, c2y, ex, ey) in Arc(current, rx, ry, rotation, large, sweep, (x, y)))
                        Curve(c1x, c1y, c2x, c2y, ex, ey);
                    if (rx == 0 || ry == 0) segments.Add(Point("line-to", x, y));
                    current = (x, y);
                    break;
                }
            }
        }
        if (segments.Count == 0 || segments[0]["command"]!.GetValue<string>() != "move-to")
            throw new ArgumentException("the path d is empty: begin it with M x y.");
        return segments;
    }

    private static IEnumerable<(double, double, double, double, double, double)> Arc(
        (double X, double Y) from, double rx, double ry, double degrees, bool large, bool sweep, (double X, double Y) to)
    {
        rx = Math.Abs(rx);
        ry = Math.Abs(ry);
        if (rx == 0 || ry == 0 || from == to) yield break;
        var phi = degrees * Math.PI / 180;
        double cos = Math.Cos(phi), sin = Math.Sin(phi);
        double dx = (from.X - to.X) / 2, dy = (from.Y - to.Y) / 2;
        double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;
        var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lambda > 1) { rx *= Math.Sqrt(lambda); ry *= Math.Sqrt(lambda); }
        var numerator = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        var coef = (large == sweep ? -1 : 1) * Math.Sqrt(Math.Max(0, numerator / (rx * rx * y1 * y1 + ry * ry * x1 * x1)));
        double cx1 = coef * rx * y1 / ry, cy1 = -coef * ry * x1 / rx;
        double cx = cos * cx1 - sin * cy1 + (from.X + to.X) / 2, cy = sin * cx1 + cos * cy1 + (from.Y + to.Y) / 2;
        var theta = Math.Atan2((y1 - cy1) / ry, (x1 - cx1) / rx);
        var delta = Math.Atan2((-y1 - cy1) / ry, (-x1 - cx1) / rx) - theta;
        if (!sweep && delta > 0) delta -= 2 * Math.PI;
        if (sweep && delta < 0) delta += 2 * Math.PI;
        var count = (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9);
        var step = delta / count;
        var t = 4.0 / 3 * Math.Tan(step / 4);
        (double X, double Y) P(double a) => (cx + rx * Math.Cos(a) * cos - ry * Math.Sin(a) * sin, cy + rx * Math.Cos(a) * sin + ry * Math.Sin(a) * cos);
        (double X, double Y) V(double a) => (-rx * Math.Sin(a) * cos - ry * Math.Cos(a) * sin, -rx * Math.Sin(a) * sin + ry * Math.Cos(a) * cos);
        for (var i = 0; i < count; i++)
        {
            double a = theta + i * step, b = a + step;
            var (pa, pb, va, vb) = (P(a), i == count - 1 ? to : P(b), V(a), V(b));
            yield return (pa.X + t * va.X, pa.Y + t * va.Y, pb.X - t * vb.X, pb.Y - t * vb.Y, pb.X, pb.Y);
        }
    }

    public static Rect Bounds(IReadOnlyList<JsonObject> segments)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        (double X, double Y) last = (0, 0);
        void Add(double x, double y)
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        foreach (var segment in segments)
        {
            if (segment["params"] is not JsonObject p) continue;
            double N(string key) => p[key]!.GetValue<double>();
            var (x, y) = (N("x"), N("y"));
            if (segment["command"]!.GetValue<string>() == "curve-to")
                for (var i = 1; i < Steps; i++)
                {
                    var t = i / Steps;
                    double u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, e = t * t * t;
                    Add(a * last.X + b * N("c1x") + c * N("c2x") + e * x, a * last.Y + b * N("c1y") + c * N("c2y") + e * y);
                }
            Add(x, y);
            last = (x, y);
        }
        return new Rect(minX, minY, Math.Max(0.01, maxX - minX), Math.Max(0.01, maxY - minY));
    }
}
