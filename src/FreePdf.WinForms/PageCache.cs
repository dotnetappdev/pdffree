using System;
using System.Collections.Generic;
using System.Drawing;

namespace FreePdf.WinForms
{
    /// <summary>
    /// Rendered pages kept for redraws, least recently used first out once over a pixel budget. One bitmap per
    /// page: a sharper or smaller rendering of the same page replaces the old one, which is still drawn
    /// (stretched) until then.
    /// </summary>
    internal sealed class PageCache : IDisposable
    {
        private readonly Dictionary<int, LinkedListNode<Entry>> _entries = new Dictionary<int, LinkedListNode<Entry>>();
        private readonly LinkedList<Entry> _order = new LinkedList<Entry>();
        private readonly long _maxPixels;
        private long _pixels;

        public PageCache(long maxPixels) => _maxPixels = maxPixels;

        public int Count => _entries.Count;

        /// <summary>The page's bitmap at any size, or null.</summary>
        public Bitmap? Get(int page)
        {
            if (!_entries.TryGetValue(page, out var node))
            {
                return null;
            }

            _order.Remove(node);
            _order.AddFirst(node);
            return node.Value.Bitmap;
        }

        public bool HasExactly(int page, int width, int height) =>
            _entries.TryGetValue(page, out var node) && node.Value.Bitmap.Width == width && node.Value.Bitmap.Height == height;

        /// <summary>Stores a bitmap, which the cache now owns, dropping old pages over the budget (never <paramref name="keep"/>).</summary>
        public void Add(int page, Bitmap bitmap, ICollection<int> keep)
        {
            Remove(page);
            var node = _order.AddFirst(new Entry(page, bitmap));
            _entries[page] = node;
            _pixels += (long)bitmap.Width * bitmap.Height;

            var last = _order.Last;
            while (_pixels > _maxPixels && last != null)
            {
                var previous = last.Previous;
                if (last != node && !keep.Contains(last.Value.Page))
                {
                    Remove(last.Value.Page);
                }

                last = previous;
            }
        }

        public void Remove(int page)
        {
            if (_entries.TryGetValue(page, out var node))
            {
                _entries.Remove(page);
                _order.Remove(node);
                _pixels -= (long)node.Value.Bitmap.Width * node.Value.Bitmap.Height;
                node.Value.Bitmap.Dispose();
            }
        }

        public void Clear()
        {
            foreach (var node in _order)
            {
                node.Bitmap.Dispose();
            }

            _order.Clear();
            _entries.Clear();
            _pixels = 0;
        }

        public void Dispose() => Clear();

        private sealed class Entry
        {
            public Entry(int page, Bitmap bitmap)
            {
                Page = page;
                Bitmap = bitmap;
            }

            public int Page { get; }

            public Bitmap Bitmap { get; }
        }
    }
}
