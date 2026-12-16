using System.Linq;
using System.Text;

namespace Deckle.Llm.Rewrite;

public sealed class DictationDocument
{
    readonly object _gate = new();
    readonly List<Block> _blocks = new();
    string _open = "";
    bool _openStartsParagraph;
    int _nextIndex;

    public int BlockCount
    {
        get { lock (_gate) return _blocks.Count; }
    }

    internal Block Add(string text, bool startsParagraph)
    {
        lock (_gate)
        {
            var block = new Block(_nextIndex++, text, startsParagraph, []);
            _blocks.Add(block);
            return block;
        }
    }

    internal void SetOpen(string text, bool startsParagraph)
    {
        lock (_gate)
        {
            _open = text;
            _openStartsParagraph = startsParagraph;
        }
    }

    internal Block[] Regroup(int blockChars)
    {
        lock (_gate)
        {
            var cut = new List<Block>();
            var group = new List<Block>();
            int length = 0;
            foreach (Block block in _blocks)
            {
                if (group.Count > 0) length += Separator(block.StartsParagraph).Length;
                group.Add(block);
                length += block.Raw.Length;
                if (length < blockChars) continue;
                cut.Add(Group(group));
                group = new List<Block>();
                length = 0;
            }
            if (group.Count > 0) cut.Add(Group(group));

            _blocks.Clear();
            _blocks.AddRange(cut);
            return cut.ToArray();
        }

        Block Group(List<Block> group) =>
            group.Count == 1
                ? group[0]
                : new Block(_nextIndex++, Join(group, block => block.Raw), group[0].StartsParagraph, group.ToArray());
    }

    internal Block[] Blocks()
    {
        lock (_gate) return _blocks.ToArray();
    }

    internal bool Apply(Block block, int generation, string? text)
    {
        if (text is null) return false;
        lock (_gate)
        {
            if (generation <= block.Generation) return false;
            block.Reading = text;
            block.Generation = generation;
            return true;
        }
    }

    internal int[] Generations()
    {
        lock (_gate) return _blocks.Select(block => block.Generation).ToArray();
    }

    public string Snapshot()
    {
        lock (_gate)
        {
            string closed = Join(_blocks, Shown);
            if (_open.Length == 0) return closed;
            if (_blocks.Count == 0) return _open;
            return closed + Separator(_openStartsParagraph) + _open;
        }

        static string Shown(Block block) =>
            block.Reading ?? (block.Children.Length > 0 ? Join(block.Children, Shown) : block.Raw);
    }

    static string Join(IReadOnlyList<Block> blocks, Func<Block, string> text)
    {
        var joined = new StringBuilder();
        for (int i = 0; i < blocks.Count; i++)
        {
            if (i > 0) joined.Append(Separator(blocks[i].StartsParagraph));
            joined.Append(text(blocks[i]));
        }
        return joined.ToString();
    }

    static string Separator(bool startsParagraph) => startsParagraph ? "\n\n" : " ";

    internal sealed class Block(int index, string raw, bool startsParagraph, Block[] children)
    {
        public int Index { get; } = index;
        public string Raw { get; } = raw;
        public bool StartsParagraph { get; } = startsParagraph;
        public Block[] Children { get; } = children;
        public string? Reading;
        public int Generation;
    }
}
