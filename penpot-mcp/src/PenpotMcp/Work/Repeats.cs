namespace PenpotMcp.Work;

/// <summary>
/// Expands the repeat of draw_shapes before any check: a shape with a repeat becomes Count shapes, the
/// i-th of a row shifted by i*Dx and i*Dy and each row by Row*RowDx and Row*RowDy; the first keeps the name, the others take it followed by their rank, or continue its number when it ends with one (Site 1, Site 2, Site 3).
/// A repeated board takes along the shapes listed after it that sit inside it, at any depth, so each copy
/// is whole; those shapes follow their own copy of the board.
/// </summary>
internal static class Repeats
{
    public const int MinCount = 2, MaxCount = 50;

    private static string Copy(string name, int i)
    {
        var digits = System.Text.RegularExpressions.Regex.Match(name, @"^(.*?)(\d+)$");
        if (i == 0) return name;
        return digits.Success && long.TryParse(digits.Groups[2].Value, out var number)
            ? digits.Groups[1].Value + (number + i).ToString().PadLeft(digits.Groups[2].Length, '0')
            : $"{name} {i + 1}";
    }

    public static IReadOnlyList<ShapeSpec> Expand(IReadOnlyList<ShapeSpec> shapes)
    {
        var result = new List<ShapeSpec>();
        var taken = new HashSet<int>();
        for (var k = 0; k < shapes.Count; k++)
        {
            if (taken.Contains(k)) continue;
            var s = shapes[k];
            if (s.Repeat is not { } repeat) { result.Add(s); continue; }
            if (repeat.Count < MinCount || repeat.Count > MaxCount || repeat.Rows < 1 || repeat.Rows > MaxCount
                || !double.IsFinite(repeat.Dx) || !double.IsFinite(repeat.Dy) || !double.IsFinite(repeat.RowDx) || !double.IsFinite(repeat.RowDy))
                throw new ArgumentException(
                    $"Nothing was drawn. repeat of {Workspace.Q(s.Name)} needs a count from {MinCount} to {MaxCount}, rows from 1 to {MaxCount} and finite dx, dy, row_dx and row_dy: give them and call again.");

            var copies = repeat.Count * repeat.Rows;
            if (repeat.Text is { } given && given.Count != copies || repeat.Texts is { } many && many.Count != copies)
                throw new ArgumentException(
                    $"Nothing was drawn. repeat of {Workspace.Q(s.Name)} draws {copies} copies (count times rows), and its text and texts need one entry per copy: give {copies} and call again.");

            var inner = new List<ShapeSpec>();
            if (s.Kind == "board")
            {
                var names = new HashSet<string>([s.Name], StringComparer.OrdinalIgnoreCase);
                for (var j = k + 1; j < shapes.Count; j++)
                {
                    if (shapes[j].Inside is not { } inside || !names.Contains(inside)) continue;
                    inner.Add(shapes[j]);
                    taken.Add(j);
                    if (shapes[j].Kind == "board") names.Add(shapes[j].Name);
                }
            }
            for (var n = 0; n < copies; n++)
            {
                var (row, i) = (n / repeat.Count, n % repeat.Count);
                var rank = n == 0 ? "" : $" {n + 1}";
                var board = s with
                {
                    Name = Copy(s.Name, n),
                    X = s.X + i * repeat.Dx + row * repeat.RowDx,
                    Y = s.Y + i * repeat.Dy + row * repeat.RowDy,
                    Text = repeat.Text?[n] ?? s.Text,
                    Texts = repeat.Texts?[n] ?? s.Texts,
                    Repeat = null,
                };
                result.Add(board);
                if (inner.Count == 0) continue;
                var renamed = inner.Select(c => c with
                {
                    Name = c.Kind == "board" ? c.Name + rank : c.Name,
                    Inside = string.Equals(c.Inside, s.Name, StringComparison.OrdinalIgnoreCase) ? board.Name : c.Inside + rank,
                }).ToList();
                result.AddRange(Expand(renamed));
            }
        }
        return result;
    }
}
