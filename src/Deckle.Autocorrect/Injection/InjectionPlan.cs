namespace Deckle.Autocorrect;

public readonly record struct InjectionPlan(int Backspaces, string Text)
{
    public bool IsNoOp => Backspaces == 0 && Text.Length == 0;

    public static InjectionPlan Compute(string current, string target)
    {
        int prefixUtf16 = 0;
        while (prefixUtf16 < current.Length && prefixUtf16 < target.Length)
        {
            int c = char.ConvertToUtf32(current, prefixUtf16);
            int t = char.ConvertToUtf32(target, prefixUtf16);
            if (c != t) break;
            prefixUtf16 += char.IsHighSurrogate(current[prefixUtf16]) ? 2 : 1;
        }

        int backspaces = 0;
        for (int i = prefixUtf16; i < current.Length; i += char.IsHighSurrogate(current[i]) ? 2 : 1)
            backspaces++;

        return new InjectionPlan(backspaces, target[prefixUtf16..]);
    }
}
