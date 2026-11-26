using System;
using System.Collections.Generic;
using System.Threading;

namespace BtbSimulator.Core
{
    public enum Outcome
    {
        Correct,          // predictie corecta
        Incorrect,        // directie gresita (se face / nu se face)
        WrongTarget       // directie corecta (se face), dar adresa de salt din tabela e gresita
    }

    public sealed class SimConfig
    {
        public BtbType Type = BtbType.FullyAssociative;
        public int Size = 64;
        public Automaton Automaton = Automaton.Parse(Automaton.TwoBitDefault);
        public int InitialState = 0;
        /// <summary>true: se aloca intrare in BTB doar pentru salturile care se fac.</summary>
        public bool AllocateOnlyTaken = false;
        /// <summary>Mapat direct: compara PC-ul complet (tag). false => aliasing intre salturi.</summary>
        public bool DirectMappedUseTag = true;

        public SimConfig Clone() => (SimConfig)MemberwiseClone();

        public string ArchName => Type == BtbType.DirectMapped ? "Mapat direct" : "Complet asociativ";

        public override string ToString() =>
            $"{ArchName}, {Size} intrari, automat {Automaton.Definition}, stare initiala {Automaton.StateName(InitialState)}";
    }

    public sealed class SimResult
    {
        public string Benchmark = "";
        public SimConfig Config = new();
        public long Total, Correct, Incorrect, WrongTarget;
        public long BtbHits, BtbMisses, Evictions;
        public long Taken;

        public double Ap => Total == 0 ? 0 : 100.0 * Correct / Total;
        public double IncorrectPct => Total == 0 ? 0 : 100.0 * Incorrect / Total;
        public double WrongTargetPct => Total == 0 ? 0 : 100.0 * WrongTarget / Total;
        public double HitRate => Total == 0 ? 0 : 100.0 * BtbHits / Total;
    }

    /// <summary>Informatii despre un singur pas (folosit in modul pas cu pas).</summary>
    public sealed class StepInfo
    {
        public long Number;
        public BranchRecord Branch;
        public bool Hit;
        public int Index = -1;          // intrarea folosita/alocata (-1 daca nu s-a alocat)
        public bool PredictedTaken;
        public long PredictedTarget;
        public Outcome Outcome;
        public int OldState = -1, NewState = -1;
        public long? EvictedPc;
        public bool Allocated;
    }

    /// <summary>Simularea propriu-zisa a unui BTB pe un trace.</summary>
    public sealed class BtbSimulation
    {
        public SimConfig Config { get; }
        public Btb Btb { get; }
        public SimResult Result { get; }

        public BtbSimulation(SimConfig cfg, string benchmark = "")
        {
            if (cfg.InitialState < 0 || cfg.InitialState >= cfg.Automaton.StateCount)
                throw new ArgumentException("Starea initiala nu exista in automat.");
            Config = cfg;
            Btb = new Btb(cfg.Type, cfg.Size, cfg.DirectMappedUseTag);
            Result = new SimResult { Benchmark = benchmark, Config = cfg };
        }

        public StepInfo Step(in BranchRecord br)
        {
            var info = new StepInfo { Number = Result.Total + 1, Branch = br };
            var fsm = Config.Automaton;

            // 1. Cautare in BTB dupa PC-ul instructiunii adusa
            int idx = Btb.Find(br.Pc);
            info.Hit = idx >= 0;
            if (info.Hit)
            {
                var e = Btb.Entries[idx];
                info.PredictedTaken = fsm.Predict(e.State);
                info.PredictedTarget = info.PredictedTaken ? e.NextPc : br.Pc + 1;
                info.OldState = e.State;
            }
            else
            {
                // MISS: instructiunea nu e prezisa ca fiind salt => se continua secvential
                info.PredictedTaken = false;
                info.PredictedTarget = br.Pc + 1;
            }

            // 2. Comparare predictie cu comportamentul real din trace
            if (info.PredictedTaken)
            {
                if (!br.Taken) info.Outcome = Outcome.Incorrect;
                else if (info.PredictedTarget == br.Target) info.Outcome = Outcome.Correct;
                else info.Outcome = Outcome.WrongTarget;
            }
            else
            {
                info.Outcome = br.Taken ? Outcome.Incorrect : Outcome.Correct;
            }

            // 3. Actualizare tabela (stare automat, LRU, nextPC)
            if (idx < 0 && (br.Taken || !Config.AllocateOnlyTaken))
            {
                idx = Btb.Allocate(br.Pc, Config.InitialState, out info.EvictedPc);
                info.Allocated = true;
                info.OldState = Config.InitialState;
            }
            if (idx >= 0)
            {
                var e = Btb.Entries[idx];
                e.Pc = br.Pc;                       // (conteaza doar la mapat direct fara tag)
                e.State = fsm.Next(e.State, br.Taken);
                if (br.Taken) e.NextPc = br.Target; // pentru NT destinatia din trace e doar PC+1
                Btb.Touch(idx);
                info.NewState = e.State;
            }
            info.Index = idx;

            // 4. Statistici
            var r = Result;
            r.Total++;
            if (br.Taken) r.Taken++;
            if (info.Hit) r.BtbHits++; else r.BtbMisses++;
            switch (info.Outcome)
            {
                case Outcome.Correct: r.Correct++; break;
                case Outcome.Incorrect: r.Incorrect++; break;
                case Outcome.WrongTarget: r.WrongTarget++; break;
            }
            r.Evictions = Btb.Evictions;
            return info;
        }

        public static SimResult Run(SimConfig cfg, Trace trace, CancellationToken ct = default)
        {
            var sim = new BtbSimulation(cfg, trace.Name);
            var list = trace.Branches;
            for (int i = 0; i < list.Count; i++)
            {
                if ((i & 0xFFFF) == 0) ct.ThrowIfCancellationRequested();
                var b = list[i];
                sim.Step(in b);
            }
            return sim.Result;
        }

        /// <summary>Ruleaza si intoarce si simularea (pentru afisarea continutului BTB).</summary>
        public static BtbSimulation RunFull(SimConfig cfg, Trace trace)
        {
            var sim = new BtbSimulation(cfg, trace.Name);
            foreach (var b in trace.Branches) sim.Step(in b);
            return sim;
        }

        /// <summary>Media aritmetica a acuratetii pe mai multe benchmark-uri.</summary>
        public static double MeanAp(IEnumerable<SimResult> results)
        {
            double s = 0; int n = 0;
            foreach (var r in results) { s += r.Ap; n++; }
            return n == 0 ? 0 : s / n;
        }
    }
}
