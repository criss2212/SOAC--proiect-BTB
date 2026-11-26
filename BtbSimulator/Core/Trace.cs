using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BtbSimulator.Core
{
    /// <summary>O instructiune de salt din fisierul .tra: &lt;TipBr AdrCrt AdrDest&gt;.</summary>
    public readonly struct BranchRecord
    {
        public readonly char Kind;     // 'T','F' conditionat; 'S' call; 'M' return; 'R' neconditionat
        public readonly bool Taken;    // 'B' = se face, 'N' = nu se face
        public readonly long Pc;
        public readonly long Target;

        public BranchRecord(bool taken, char kind, long pc, long target)
        {
            Taken = taken; Kind = kind; Pc = pc; Target = target;
        }

        public string Code => $"{(Taken ? 'B' : 'N')}{Kind}";

        public string KindName => Kind switch
        {
            'T' or 'F' => "conditionat",
            'S' => "call",
            'M' => "return",
            'R' => "neconditionat",
            _ => "?"
        };
    }

    public enum AddressFormat { Auto, Decimal, Hex }

    public sealed class Trace
    {
        public string Name { get; }
        public string SourcePath { get; }
        public bool IsSynthetic { get; }
        public IReadOnlyList<BranchRecord> Branches { get; }
        public int SkippedLines { get; }
        public bool ParsedAsHex { get; }

        public Trace(string name, IReadOnlyList<BranchRecord> branches, string sourcePath = "",
                     bool isSynthetic = false, int skipped = 0, bool hex = false)
        {
            Name = name; Branches = branches; SourcePath = sourcePath;
            IsSynthetic = isSynthetic; SkippedLines = skipped; ParsedAsHex = hex;
        }

        public long TakenCount
        {
            get { long c = 0; foreach (var b in Branches) if (b.Taken) c++; return c; }
        }

        public override string ToString() => IsSynthetic ? Name + " (sintetic)" : Name;

        // ------------------------------------------------------------------ parsare

        public static Trace Load(string path, AddressFormat format = AddressFormat.Auto)
        {
            string[] lines = File.ReadAllLines(path);
            return Parse(Path.GetFileNameWithoutExtension(path), lines, format, path);
        }

        public static Trace Parse(string name, IEnumerable<string> lines, AddressFormat format = AddressFormat.Auto,
                                  string sourcePath = "")
        {
            // Pas 1: tokenizare + recunoastere linii valide
            var raw = new List<(bool taken, char kind, string pc, string dst)>();
            int skipped = 0;
            bool sawHexDigit = false;

            foreach (string line0 in lines)
            {
                string line = line0.Trim();
                if (line.Length == 0) continue;
                string[] tok = line.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length < 3 || tok[0].Length != 2) { skipped++; continue; }

                char d = char.ToUpperInvariant(tok[0][0]);
                char k = char.ToUpperInvariant(tok[0][1]);
                if ((d != 'B' && d != 'N') || "TFSMR".IndexOf(k) < 0) { skipped++; continue; }

                string a = Strip0x(tok[1]), b = Strip0x(tok[2]);
                if (!IsHexString(a) || !IsHexString(b)) { skipped++; continue; }
                if (HasHexLetter(a) || HasHexLetter(b) || tok[1].StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    sawHexDigit = true;

                raw.Add((d == 'B', k, a, b));
            }

            bool hex = format == AddressFormat.Hex || (format == AddressFormat.Auto && sawHexDigit);
            var style = hex ? NumberStyles.HexNumber : NumberStyles.Integer;

            var list = new List<BranchRecord>(raw.Count);
            foreach (var r in raw)
            {
                if (long.TryParse(r.pc, style, CultureInfo.InvariantCulture, out long pc) &&
                    long.TryParse(r.dst, style, CultureInfo.InvariantCulture, out long dst))
                    list.Add(new BranchRecord(r.taken, r.kind, pc, dst));
                else
                    skipped++;
            }

            return new Trace(name, list, sourcePath, false, skipped, hex);
        }

        private static string Strip0x(string s) =>
            s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? s.Substring(2) : s;

        private static bool IsHexString(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        private static bool HasHexLetter(string s)
        {
            foreach (char c in s) if (char.IsLetter(c)) return true;
            return false;
        }

        public void Save(string path)
        {
            using var w = new StreamWriter(path);
            foreach (var b in Branches)
                w.WriteLine($"{b.Code}\t{b.Pc}\t{b.Target}");
        }
    }
}
