using System;
using System.Collections.Generic;

namespace BtbSimulator.Core
{
    /// <summary>
    /// Generator de trace-uri de test in formatul .tra (BT/NT/BS/BM/BR AdrCrt AdrDest).
    /// Programele (sortare, Hanoi, dame, permutari, inmultire de matrici) sunt executate efectiv,
    /// iar fiecare salt este emis la o adresa fixa din "codul" programului, ca intr-un trace real.
    /// Se folosesc pentru testare atunci cand nu sunt disponibile fisierele .tra Stanford.
    /// </summary>
    public static class SyntheticTraces
    {
        private sealed class B
        {
            public readonly List<BranchRecord> L = new();
            // conditionat: daca 'taken' sare la 'target', altfel continua la pc+1
            public bool Cond(long pc, long target, bool taken)
            {
                L.Add(new BranchRecord(taken, 'T', pc, taken ? target : pc + 1));
                return taken;
            }
            public void Call(long pc, long target) => L.Add(new BranchRecord(true, 'S', pc, target));
            public void Ret(long pc, long returnTo) => L.Add(new BranchRecord(true, 'M', pc, returnTo));
            public void Jmp(long pc, long target) => L.Add(new BranchRecord(true, 'R', pc, target));
        }

        public static List<Trace> All()
        {
            return new List<Trace>
            {
                Bubble(), Hanoi(), Queens(), Perm(), Matrix(), QuickSort()
            };
        }

        private static Trace Make(string name, B b) => new Trace(name, b.L, "", true);

        // ---------------------------------------------------------------- bubble sort
        public static Trace Bubble(int n = 120, int seed = 1)
        {
            var b = new B();
            var rnd = new Random(seed);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = rnd.Next(1000);

            b.Call(2, 10);                                        // main: BSR bubble
            for (int i = 0; ; i++)
            {
                if (b.Cond(11, 30, !(i < n - 1))) break;          // for i: iesire din bucla
                for (int j = 0; ; j++)
                {
                    if (b.Cond(13, 24, !(j < n - 1 - i))) break;  // for j
                    if (!b.Cond(15, 21, !(a[j] > a[j + 1])))       // if a[j] > a[j+1] (sare peste swap daca nu)
                    { (a[j], a[j + 1]) = (a[j + 1], a[j]); }
                    b.Jmp(22, 13);                                // BRA inapoi la testul buclei j
                }
                b.Jmp(25, 11);
            }
            b.Ret(30, 3);                                         // MOV PC,RA
            return Make("bubble", b);
        }

        // ---------------------------------------------------------------- turnurile din Hanoi
        public static Trace Hanoi(int disks = 12)
        {
            var b = new B();
            void Move(long retTo) { b.Ret(61, retTo); }           // procedura de afisare: doar return
            void H(int n, long retTo)
            {
                if (b.Cond(41, 52, n == 0)) { b.Ret(52, retTo); return; }  // if n==0 return
                b.Call(43, 40); H(n - 1, 44);                     // hanoi(n-1, a, c, b)
                b.Call(44, 60); Move(45);                         // move(a, b)
                b.Call(46, 40); H(n - 1, 47);                     // hanoi(n-1, c, b, a)
                b.Jmp(47, 52);
                b.Ret(52, retTo);
            }
            b.Call(2, 40); H(disks, 3);
            return Make("hanoi", b);
        }

        // ---------------------------------------------------------------- problema damelor
        public static Trace Queens(int n = 8)
        {
            var b = new B();
            var col = new bool[n]; var d1 = new bool[2 * n]; var d2 = new bool[2 * n];
            int solutions = 0;
            void Place(int r, long retTo)
            {
                if (b.Cond(81, 99, r == n)) { solutions++; b.Ret(99, retTo); return; }
                for (int c = 0; ; c++)
                {
                    if (b.Cond(83, 99, !(c < n))) break;
                    bool free = !b.Cond(85, 96, col[c]) && !b.Cond(86, 96, d1[r + c]) && !b.Cond(87, 96, d2[r - c + n]);
                    if (free)
                    {
                        col[c] = d1[r + c] = d2[r - c + n] = true;
                        b.Call(90, 80); Place(r + 1, 91);
                        col[c] = d1[r + c] = d2[r - c + n] = false;
                    }
                    b.Jmp(96, 83);
                }
                b.Ret(99, retTo);
            }
            b.Call(2, 80); Place(0, 3);
            return Make("queens", b);
        }

        // ---------------------------------------------------------------- generare permutari
        public static Trace Perm(int n = 7)
        {
            var b = new B();
            var p = new int[n];
            for (int i = 0; i < n; i++) p[i] = i;
            void Gen(int k, long retTo)
            {
                if (b.Cond(121, 138, k == n)) { b.Ret(138, retTo); return; }
                for (int i = k; ; i++)
                {
                    if (b.Cond(123, 138, !(i < n))) break;
                    (p[k], p[i]) = (p[i], p[k]);
                    b.Call(126, 120); Gen(k + 1, 127);
                    (p[k], p[i]) = (p[i], p[k]);
                    b.Jmp(130, 123);
                }
                b.Ret(138, retTo);
            }
            b.Call(2, 120); Gen(0, 3);
            return Make("perm", b);
        }

        // ---------------------------------------------------------------- inmultire de matrici
        public static Trace Matrix(int n = 24)
        {
            var b = new B();
            b.Call(2, 160);
            for (int i = 0; ; i++)
            {
                if (b.Cond(161, 190, !(i < n))) break;
                for (int j = 0; ; j++)
                {
                    if (b.Cond(163, 186, !(j < n))) break;
                    for (int k = 0; ; k++)
                    {
                        if (b.Cond(165, 182, !(k < n))) break;
                        b.Jmp(170, 165);
                    }
                    b.Jmp(183, 163);
                }
                b.Jmp(187, 161);
            }
            b.Ret(190, 3);
            return Make("matrix", b);
        }

        // ---------------------------------------------------------------- quicksort recursiv
        public static Trace QuickSort(int n = 400, int seed = 7)
        {
            var b = new B();
            var rnd = new Random(seed);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = rnd.Next(10000);
            void Qs(int lo, int hi, long retTo)
            {
                if (b.Cond(201, 239, lo >= hi)) { b.Ret(239, retTo); return; }
                int pivot = a[(lo + hi) / 2], i = lo, j = hi;
                while (!b.Cond(204, 225, i > j))
                {
                    while (!b.Cond(206, 209, !(a[i] < pivot))) { i++; b.Jmp(208, 206); }
                    while (!b.Cond(210, 213, !(a[j] > pivot))) { j--; b.Jmp(212, 210); }
                    if (!b.Cond(214, 220, i > j)) { (a[i], a[j]) = (a[j], a[i]); i++; j--; }
                    b.Jmp(221, 204);
                }
                b.Call(226, 200); Qs(lo, j, 227);
                b.Call(228, 200); Qs(i, hi, 229);
                b.Ret(239, retTo);
            }
            b.Call(2, 200); Qs(0, n - 1, 3);
            return Make("quicksort", b);
        }
    }
}
