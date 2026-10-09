using System.Collections.Generic;

namespace AspClassic.Core.Structure
{
    /// <summary>Pilha de blocos abertos. Persiste entre segmentes &lt;% %&gt; (R2).</summary>
    internal sealed class BlockStack
    {
        private readonly List<OpenBlock> _items = new List<OpenBlock>();

        public int Count => _items.Count;
        public BlockKind TopKind => _items[_items.Count - 1].Kind;

        public void Push(BlockKind kind, int start, int openerEnd, int line)
        {
            _items.Add(new OpenBlock(kind, start, openerEnd, line));
        }

        public OpenBlock Pop()
        {
            var b = _items[_items.Count - 1];
            _items.RemoveAt(_items.Count - 1);
            return b;
        }
    }

    internal struct OpenBlock
    {
        public OpenBlock(BlockKind kind, int start, int openerEnd, int line)
        {
            Kind = kind;
            Start = start;
            OpenerEnd = openerEnd;
            Line = line;
        }

        public BlockKind Kind;
        public int Start;
        public int OpenerEnd;
        public int Line;
    }
}
