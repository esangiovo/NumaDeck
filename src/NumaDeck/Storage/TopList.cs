using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Keeps only the items with the largest sizes, without storing the others. Safe to fill from several threads.
    /// </summary>
    internal class TopList<T>
    {
        private readonly int capacity;
        // Binary heap with the smallest kept item at the top, ready to be replaced.
        private readonly List<KeyValuePair<long, T>> heap = new List<KeyValuePair<long, T>>();
        private long threshold = long.MinValue;

        public TopList(int maximum)
        {
            capacity = maximum;
        }

        /// <summary>Quick answer, without a lock, for the vast majority of items, which are too small.</summary>
        public bool Accepts(long size) => size > System.Threading.Volatile.Read(ref threshold);

        public void Add(long size, T item)
        {
            if (!Accepts(size))
                return;
            lock (heap)
            {
                var entry = new KeyValuePair<long, T>(size, item);
                if (heap.Count < capacity)
                {
                    heap.Add(entry);
                    MoveUp(heap.Count - 1);
                }
                else if (size > heap[0].Key)
                {
                    heap[0] = entry;
                    MoveDown();
                }

                if (heap.Count == capacity)
                    System.Threading.Volatile.Write(ref threshold, heap[0].Key);
            }
        }

        /// <summary>The kept items, largest first.</summary>
        public List<T> ToSortedList()
        {
            lock (heap)
            {
                var sorted = new List<KeyValuePair<long, T>>(heap);
                sorted.Sort((a, b) => b.Key.CompareTo(a.Key));
                return sorted.ConvertAll(x => x.Value);
            }
        }

        private void MoveUp(int i)
        {
            while (i > 0 && heap[i].Key < heap[(i - 1) / 2].Key)
            {
                Swap(i, (i - 1) / 2);
                i = (i - 1) / 2;
            }
        }

        private void MoveDown()
        {
            int i = 0;
            for (;;)
            {
                int smallest = i;
                for (int child = i * 2 + 1; child <= i * 2 + 2 && child < heap.Count; child++)
                {
                    if (heap[child].Key < heap[smallest].Key)
                        smallest = child;
                }

                if (smallest == i)
                    return;
                Swap(i, smallest);
                i = smallest;
            }
        }

        private void Swap(int a, int b)
        {
            var x = heap[a];
            heap[a] = heap[b];
            heap[b] = x;
        }
    }
}
