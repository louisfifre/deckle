namespace PenpotMcp.Work;

/// <summary>
/// Expands the repeat of draw_shapes before any check: a shape with a repeat becomes Count shapes, the
/// i-th shifted by i*Dx and i*Dy; the first keeps the name, the others take it followed by their rank.
/// A repeated board takes along the shapes listed after it that sit inside it, at any depth, so each copy
/// is whole; those shapes follow their own copy of the board.
/// </summary>
internal static class Repeats
{
    public const int MinCount = 2, MaxCount = 50;

    public static IReadOnlyList<ShapeSpec> Expand(IReadOnlyList<ShapeSpec> shapes)
    {
        var result = new List<ShapeSpec>();
        var taken = new HashSet<int>();
        for (var k = 0; k < shapes.Count; k++)
        {
            if (taken.Contains(k)) continue;
            var s = shapes[k];
            if (s.Repeat is not { } repeat) { result.Add(s); continue; }
            if (repeat.Count < MinCount || repeat.Count > MaxCount || !double.IsFinite(repeat.Dx) || !double.IsFinite(repeat.Dy))
                throw new ArgumentException(
                    $"Nothing was drawn. repeat of {Workspace.Q(s.Name)} needs a count from {MinCount} to {MaxCount} and finite dx and dy: give them and call again.");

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
            for (var i = 0; i < repeat.Count; i++)
            {
                var rank = i == 0 ? "" : $" {i + 1}";
                var board = s with { Name = s.Name + rank, X = s.X + i * repeat.Dx, Y = s.Y + i * repeat.Dy, Repeat = null };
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
