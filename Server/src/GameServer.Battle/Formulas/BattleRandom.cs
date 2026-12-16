using System;
using System.Collections.Generic;

namespace TranKyLoanThe.GameServer.Battle
{
    // lib.RandomSeed is combat-only. Never use this sequence for accounts or loot.
    public sealed class BattleRandom
    {
        public readonly struct Draw
        {
            public int Index { get; }
            public uint State { get; }
            public int Minimum { get; }
            public int Maximum { get; }
            public string Tag { get; }
            public int Value { get; }

            internal Draw(int index,uint state,int minimum,int maximum,string tag,int value)
            {
                Index=index;
                State=state;
                Minimum=minimum;
                Maximum=maximum;
                Tag=tag;
                Value=value;
            }
        }

        private uint state;
        private readonly List<Draw> trace=new List<Draw>();
        public IReadOnlyList<Draw> Trace { get; }
        public int Wave { get; }
        public uint Seed { get; }

        // goNextBattle increments currentEnemyTeam before indexing arrSeed (one-based).
        public BattleRandom(IReadOnlyList<uint> seeds,int wave)
        {
            if (wave<1 || wave>seeds.Count) throw new ArgumentOutOfRangeException(nameof(wave));
            Wave=wave;
            Seed=state=seeds[wave-1];
            Trace=trace.AsReadOnly();
        }

        public int Next(int minimum,int maximum,string? tag=null)
        {
            if (maximum<minimum) throw new ArgumentOutOfRangeException(nameof(maximum));
            state=unchecked(state*1664525u+1013904223u);
            long width=(long)maximum-minimum+1;
            int value=(int)(minimum+state%width);
            trace.Add(new Draw(trace.Count+1,state,minimum,maximum,tag??"default",value));
            return value;
        }

        // Compares server-generated draws only. This cannot establish the result of a fight.
        public void CheckTrace(BattleRandom recorded)
        {
            if (Wave!=recorded.Wave || Seed!=recorded.Seed)
                throw new InvalidOperationException("Random wave or seed differs.");
            for (int i=0;i<Math.Min(trace.Count,recorded.trace.Count);i++)
            {
                var a=trace[i];
                var b=recorded.trace[i];
                if (a.Tag!=b.Tag || a.Minimum!=b.Minimum || a.Maximum!=b.Maximum ||
                    a.Index!=b.Index || a.State!=b.State || a.Value!=b.Value)
                    throw new InvalidOperationException($"Random trace differs at draw {i+1}.");
            }
            if (trace.Count!=recorded.trace.Count)
                throw new InvalidOperationException($"Random trace length differs after {Math.Min(trace.Count,recorded.trace.Count)} draws.");
        }
    }
}
