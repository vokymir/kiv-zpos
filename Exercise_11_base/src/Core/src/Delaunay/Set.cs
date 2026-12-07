using System.Collections;
using System.Collections.Generic;

namespace Core.Delaunay
{
    internal class Set<T> : IEnumerable<T> where T : notnull
    {
        private readonly SortedList<T, int> list;

        public Set()
        {
            list = new SortedList<T, int>();
        }

        public void Add(T k)
        {
            if (!list.ContainsKey(k))
                list.Add(k, 0);
        }

        public int Count => list.Count;

        public void DeepCopy(Set<T> other)
        {
            list.Clear();
            foreach (T k in other.list.Keys)
                Add(k);
        }

        public IEnumerator<T> GetEnumerator()
        {
            return list.Keys.GetEnumerator();
        }

        public void Clear()
        {
            list.Clear();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}