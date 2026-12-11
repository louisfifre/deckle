using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal static class AnytypeV2OpBatch
{
    private const int MaxOps = 512;

    internal static JsonObject ToBody(IReadOnlyList<AnytypeV2Op> ops, AnytypeV2OpScope endpoint)
    {
        ArgumentNullException.ThrowIfNull(ops);
        if (ops.Count is < 1 or > MaxOps)
            throw new ArgumentException($"A batch holds 1 to {MaxOps} ops, not {ops.Count}.", nameof(ops));

        var array = new JsonArray();
        for (int index = 0; index < ops.Count; index++)
        {
            AnytypeV2Op op = ops[index];
            if (!op.Scope.HasFlag(endpoint))
                throw new ArgumentException(
                    $"ops[{index}] is {op.Kind}, which a {endpoint.ToString().ToLowerInvariant()} PATCH does not accept.",
                    nameof(ops));
            array.Add(op.Json.DeepClone());
        }
        return new JsonObject { ["ops"] = array };
    }
}
