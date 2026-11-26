using System;
using System.Text;

namespace BtbSimulator.Core
{
    /// <summary>
    /// Automat de predictie descris printr-un sir de forma "BCBAADCD:12".
    /// Partea dinaintea ':' contine tranzitiile: pentru fiecare stare (A, B, C, ...)
    /// starea urmatoare pentru intrarea 0, apoi pentru intrarea 1.
    /// Numarul de dupa ':' (zecimal) vazut in binar da iesirile (predictiile):
    /// bitul cel mai putin semnificativ corespunde starii A, urmatorul starii B etc.
    /// </summary>
    public sealed class Automaton
    {
        public string Definition { get; }
        public int StateCount { get; }

        private readonly int[,] _next;     // [stare, intrare]
        private readonly bool[] _output;   // predictie: true = saltul se face

        private Automaton(string definition, int[,] next, bool[] output)
        {
            Definition = definition;
            _next = next;
            _output = output;
            StateCount = output.Length;
        }

        public const string TwoBitDefault = "BCBAADCD:12";
        public const string OneBitDefault = "ABAB:2";

        public static Automaton Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new FormatException("Definitia automatului este goala.");

            string s = text.Trim().ToUpperInvariant();
            int colon = s.IndexOf(':');
            if (colon <= 0 || colon == s.Length - 1)
                throw new FormatException("Formatul corect este <tranzitii>:<iesiri>, de ex. BCBAADCD:12");

            string trans = s.Substring(0, colon).Trim();
            string outs = s.Substring(colon + 1).Trim();

            if (trans.Length % 2 != 0)
                throw new FormatException("Sirul de tranzitii trebuie sa aiba lungime para (2 tranzitii pe stare).");

            int n = trans.Length / 2;
            if (n < 1 || n > 26)
                throw new FormatException("Numarul de stari trebuie sa fie intre 1 si 26.");

            var next = new int[n, 2];
            for (int i = 0; i < trans.Length; i++)
            {
                int st = trans[i] - 'A';
                if (st < 0 || st >= n)
                    throw new FormatException($"Starea '{trans[i]}' nu exista (automatul are {n} stari: A..{(char)('A' + n - 1)}).");
                next[i / 2, i % 2] = st;
            }

            if (!long.TryParse(outs, out long outVal) || outVal < 0)
                throw new FormatException("Partea de dupa ':' trebuie sa fie un numar natural (zecimal).");
            if (n < 63 && outVal >= (1L << n))
                throw new FormatException($"Valoarea iesirilor ({outVal}) nu incape pe {n} biti.");

            var output = new bool[n];
            for (int i = 0; i < n; i++)
                output[i] = ((outVal >> i) & 1) == 1;

            return new Automaton($"{trans}:{outVal}", next, output);
        }

        public int Next(int state, bool taken) => _next[state, taken ? 1 : 0];

        public bool Predict(int state) => _output[state];

        public static string StateName(int state) => ((char)('A' + state)).ToString();

        /// <summary>Tabelul automatului, pentru afisare.</summary>
        public string Describe()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Automat {Definition}  ({StateCount} stari)");
            sb.AppendLine("Stare | intrare=0 | intrare=1 | Predictie");
            for (int i = 0; i < StateCount; i++)
                sb.AppendLine($"  {StateName(i)}   |     {StateName(_next[i, 0])}     |     {StateName(_next[i, 1])}     |     {(_output[i] ? 1 : 0)}");
            return sb.ToString();
        }
    }
}
