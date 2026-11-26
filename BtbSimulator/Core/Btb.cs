using System;
using System.Collections.Generic;

namespace BtbSimulator.Core
{
    public enum BtbType { DirectMapped, FullyAssociative }

    /// <summary>O intrare din BTB: PC instr. de branch | Next PC (prezis) | Biti predictie (+ LRU).</summary>
    public sealed class BtbEntry
    {
        public bool Valid;
        public long Pc;        // PC-ul instructiunii de salt (tag)
        public long NextPc;    // adresa destinatie prezisa
        public int State;      // starea automatului de predictie
        public long LastUse;   // momentul ultimei folosiri (pentru afisarea LRU)
    }

    /// <summary>
    /// Branch Target Buffer mapat direct sau complet asociativ (evacuare LRU).
    /// </summary>
    public sealed class Btb
    {
        public BtbType Type { get; }
        public int Size { get; }
        /// <summary>Doar pentru mapat direct: daca e false, nu se compara PC-ul (tag-ul),
        /// orice intrare valida de la index produce hit => apare aliasing / interferenta.</summary>
        public bool UseTag { get; }

        public BtbEntry[] Entries { get; }

        // structuri auxiliare pentru complet asociativ: cautare O(1) si lista LRU O(1)
        private readonly Dictionary<long, int> _map = new();
        private readonly LinkedList<int> _lru = new();          // primul = cel mai recent folosit
        private readonly LinkedListNode<int>?[] _nodes;
        private long _clock;

        public long Evictions { get; private set; }

        public Btb(BtbType type, int size, bool useTag = true)
        {
            if (size < 1) throw new ArgumentOutOfRangeException(nameof(size));
            Type = type; Size = size; UseTag = useTag;
            Entries = new BtbEntry[size];
            for (int i = 0; i < size; i++) Entries[i] = new BtbEntry(); // adrese destinatie = 0
            _nodes = new LinkedListNode<int>?[size];
        }

        public int IndexOf(long pc) => (int)(((pc % Size) + Size) % Size);

        /// <summary>Cauta PC-ul in tabela. Intoarce indexul intrarii (hit) sau -1 (miss).</summary>
        public int Find(long pc)
        {
            if (Type == BtbType.DirectMapped)
            {
                int i = IndexOf(pc);
                var e = Entries[i];
                if (e.Valid && (!UseTag || e.Pc == pc)) return i;
                return -1;
            }
            return _map.TryGetValue(pc, out int idx) ? idx : -1;
        }

        /// <summary>Aloca o intrare pentru PC (eventual evacuand alta). Intoarce indexul si PC-ul evacuat.</summary>
        public int Allocate(long pc, int initialState, out long? evictedPc)
        {
            evictedPc = null;
            int idx;
            if (Type == BtbType.DirectMapped)
            {
                idx = IndexOf(pc);
                if (Entries[idx].Valid) { evictedPc = Entries[idx].Pc; Evictions++; }
            }
            else
            {
                if (_map.Count < Size)
                {
                    idx = _map.Count; // intrarile se ocupa in ordine, nu se sterg niciodata
                }
                else
                {
                    idx = _lru.Last!.Value;          // cel mai putin recent folosit
                    evictedPc = Entries[idx].Pc;
                    _map.Remove(Entries[idx].Pc);
                    Evictions++;
                }
                _map[pc] = idx;
            }

            var e = Entries[idx];
            e.Valid = true;
            e.Pc = pc;
            e.NextPc = 0;
            e.State = initialState;
            Touch(idx);
            return idx;
        }

        /// <summary>Marcheaza intrarea ca cea mai recent folosita (actualizare LRU).</summary>
        public void Touch(int idx)
        {
            Entries[idx].LastUse = ++_clock;
            if (Type != BtbType.FullyAssociative) return;
            var node = _nodes[idx];
            if (node != null) _lru.Remove(node);
            _nodes[idx] = _lru.AddFirst(idx);
        }

        /// <summary>Ordinea LRU a unei intrari: 0 = cea mai recent folosita. -1 daca e invalida.</summary>
        public int LruRank(int idx)
        {
            if (!Entries[idx].Valid) return -1;
            int r = 0;
            foreach (var e in Entries)
                if (e.Valid && e.LastUse > Entries[idx].LastUse) r++;
            return r;
        }

        public int ValidCount
        {
            get { int c = 0; foreach (var e in Entries) if (e.Valid) c++; return c; }
        }
    }
}
