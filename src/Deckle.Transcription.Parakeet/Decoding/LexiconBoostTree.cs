namespace Deckle.Transcription.Parakeet.Decoding;

// Context biasing for the greedy TDT decoder, after the phrase-boosting tree of
// NeMo's GPU-PB (TurboBias, arXiv 2508.07014), carried to a single greedy pass on
// the CPU.

internal sealed class LexiconBoostTree
{
    public const int Root = 0;

    private readonly Transition[][] _transitions;
    private readonly Dictionary<int, Transition>[] _byToken;

    private LexiconBoostTree(Transition[][] transitions, Dictionary<int, Transition>[] byToken, int termCount)
    {
        _transitions = transitions;
        _byToken = byToken;
        TermCount = termCount;
    }

    public int TermCount { get; }

    public int NodeCount => _transitions.Length;

    public readonly record struct Transition(int Token, int Next, float Bonus);

    public ReadOnlySpan<Transition> From(int state) => _transitions[state];

    public float BonusOf(int state, int token) =>
        _byToken[state].TryGetValue(token, out Transition step) ? step.Bonus : 0f;

    public int Advance(int state, int token)
    {
        if (_byToken[state].TryGetValue(token, out Transition step)) return step.Next;
        if (state != Root && _byToken[Root].TryGetValue(token, out step)) return step.Next;
        return Root;
    }

    public static LexiconBoostTree? Build(IEnumerable<string> terms, IReadOnlyList<string> tokenTexts, float strength)
    {
        ArgumentNullException.ThrowIfNull(terms);
        ArgumentNullException.ThrowIfNull(tokenTexts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(strength);

        var trie = new Trie();
        int termCount = 0;
        foreach (string term in terms)
        {
            string key = Key(term);
            if (key.Length > 1 && trie.Insert(key)) termCount++;
        }

        if (termCount == 0) return null;

        var byFirstChar = new Dictionary<char, List<(int Id, string Text)>>();
        for (int id = 0; id < tokenTexts.Count; id++)
        {
            string text = tokenTexts[id].ToLowerInvariant();
            if (text.Length == 0) continue;
            if (!byFirstChar.TryGetValue(text[0], out var bucket))
            {
                byFirstChar[text[0]] = bucket = [];
            }
            bucket.Add((id, text));
        }

        int nodeCount = trie.Count;
        var transitions = new Transition[nodeCount][];
        var byToken = new Dictionary<int, Transition>[nodeCount];
        for (int node = 0; node < nodeCount; node++)
        {
            var steps = new List<Transition>();
            foreach (char first in trie.Children(node).Keys)
            {
                if (!byFirstChar.TryGetValue(first, out var bucket)) continue;
                foreach ((int id, string text) in bucket)
                {
                    int landing = trie.Walk(node, text);
                    if (landing < 0) continue;

                    float bonus = trie.Depth(landing) <= 1 ? 0f : strength * trie.Depth(landing) / trie.ShortestTermThrough(landing);
                    int next = trie.IsTerminal(landing) && trie.Children(landing).Count == 0 ? Root : landing;
                    steps.Add(new Transition(id, next, bonus));
                }
            }

            transitions[node] = [.. steps];
            byToken[node] = steps.ToDictionary(s => s.Token);
        }

        return new LexiconBoostTree(transitions, byToken, termCount);
    }

    private static string Key(string term) =>
        " " + string.Join(' ', term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private sealed class Trie
    {
        private readonly List<Dictionary<char, int>> _children = [new()];
        private readonly List<int> _depth = [0];
        private readonly List<bool> _terminal = [false];
        private readonly List<int> _shortest = [int.MaxValue];

        public int Count => _children.Count;

        public Dictionary<char, int> Children(int node) => _children[node];
        public int Depth(int node) => _depth[node];
        public bool IsTerminal(int node) => _terminal[node];
        public int ShortestTermThrough(int node) => _shortest[node];

        public bool Insert(string key)
        {
            int node = 0;
            var path = new List<int>(key.Length + 1) { 0 };
            foreach (char c in key)
            {
                if (!_children[node].TryGetValue(c, out int child))
                {
                    child = _children.Count;
                    _children.Add([]);
                    _depth.Add(_depth[node] + 1);
                    _terminal.Add(false);
                    _shortest.Add(int.MaxValue);
                    _children[node][c] = child;
                }
                node = child;
                path.Add(node);
            }

            if (_terminal[node]) return false;
            _terminal[node] = true;
            foreach (int n in path)
            {
                _shortest[n] = Math.Min(_shortest[n], key.Length);
            }
            return true;
        }

        public int Walk(int node, string text)
        {
            foreach (char c in text)
            {
                if (!_children[node].TryGetValue(c, out node)) return -1;
            }
            return node;
        }
    }
}
