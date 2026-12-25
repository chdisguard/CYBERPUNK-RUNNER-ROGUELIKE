using System;
using System.Collections.Generic;

namespace Neon.Rhythm
{
    [Serializable]
    public struct Atmosphere
    {
        public float Energy, Attack, Brightness, Bass, Tension, Valence, Drive;
        internal static Atmosphere Mix(Atmosphere a, Atmosphere b, float t)
        {
            float u = 1-t;
            return new Atmosphere {
                Energy = u*a.Energy+t*b.Energy, Attack = u*a.Attack+t*b.Attack,
                Brightness = u*a.Brightness+t*b.Brightness, Bass = u*a.Bass+t*b.Bass,
                Tension = u*a.Tension+t*b.Tension, Valence = u*a.Valence+t*b.Valence,
                Drive = u*a.Drive+t*b.Drive
            };
        }
    }

    public readonly struct Phrase
    {
        public readonly double Start, End;
        public readonly int Id, Occurrence;
        public readonly float Similarity;
        public Phrase(double start, double end, int id, int occurrence, float similarity)
        {
            Start = start; End = end; Id = id; Occurrence = occurrence; Similarity = similarity;
        }
        public string Name => Id == 0 ? "—" : ((char)('A'+(Id-1)%26)).ToString() +
            (Id > 26 ? ((Id-1)/26+1).ToString() : "");
    }

    public sealed partial class MusicMap
    {
        public static Atmosphere EqualWeights => new Atmosphere {
            Drive = 1, Energy = 1, Attack = 1, Bass = 1, Brightness = 1, Tension = 1, Valence = 1
        };
        readonly Atmosphere[] curve;
        readonly float[] transients;
        internal readonly TrackTempo timeline;
        readonly double origin;
        public double Seconds(double beat)=>timeline?.Seconds(beat)??(origin+beat*beatSeconds);
        public double Beat(double time)=>timeline?.Beat(time)??((time-origin)/beatSeconds);
        public float Accent(double time)
        {
            int center=(int)Math.Round(time/hop);
            float peak=0;
            for(int i=Math.Max(0,center-1);i<=Math.Min(center+1,transients.Length-1);i++)
                peak=Math.Max(peak,transients[i]);
            return peak;
        }
        readonly double hop;
        public readonly double Duration;
        public readonly IReadOnlyList<Phrase> Phrases;

        internal MusicMap(List<SoundFrame> frames, double dt, double duration, double first,
            double bar, int meter, int minBars, int maxBars, float match, float smooth,
            float energyWeight, float attackWeight, float bassWeight, float tensionWeight,
            Atmosphere? variationWeights = null, TrackTempo timeline=null)
        {
            this.timeline=timeline;
            origin=first;
            transients=new float[frames.Count];
            beatSeconds = bar/meter;
            barSeconds = bar;
            weights = variationWeights ?? EqualWeights;
            Duration = duration;
            hop = dt;
            curve = new Atmosphere[frames.Count];
            float Scale(Func<SoundFrame,float> read)
            {
                var values = frames.ConvertAll(x => read(x));
                values.Sort();
                return Math.Max(.0001f, values[(int)((values.Count-1)*.95)]);
            }
            float loud = Scale(x=>x.Energy), onset = Scale(x=>x.Attack);
            float weight = Math.Max(.001f, energyWeight+attackWeight+bassWeight+tensionWeight);
            float alpha = (float)(1-Math.Exp(-dt/Math.Max(.001,smooth)));
            for (int i = 0; i < curve.Length; i++)
            {
                var x = frames[i];
                float energy = Math.Min(1, x.Energy/loud);
                float gate = Math.Min(1, energy*5);
                var a = new Atmosphere {
                    Energy = energy, Attack = gate*Math.Min(1,x.Attack/onset),
                    Bass = x.Bass*gate, Brightness = x.Brightness*gate,
                    Tension = x.Tension*gate, Valence = .5f+.5f*x.Valence*gate
                };
                a.Drive = (energyWeight*a.Energy + attackWeight*a.Attack +
                    bassWeight*a.Bass + tensionWeight*a.Tension)/weight;
                transients[i]=a.Attack;
                curve[i] = i == 0 ? a : Atmosphere.Mix(curve[i-1],a,alpha);
            }
            // Zero-phase smoothing avoids shifting peaks into the next phrase.
            for (int i = curve.Length-2; i >= 0; i--)
                curve[i] = Atmosphere.Mix(curve[i+1],curve[i],alpha);
            driveArea = new double[curve.Length];
            for (int i = 1; i < curve.Length; i++)
                driveArea[i] = driveArea[i-1] + dt*.5*(curve[i-1].Drive+curve[i].Drive);
            Phrases = PhraseMatcher.Find(frames,dt,duration,first,bar,meter,minBars,maxBars,match,timeline);
        }

        public Atmosphere Evaluate(double seconds)
        {
            double at = Math.Max(0,Math.Min(curve.Length-1,seconds/hop));
            int i = (int)at;
            return Atmosphere.Mix(curve[i],curve[Math.Min(i+1,curve.Length-1)],(float)(at-i));
        }

        public void Locate(double time, out Phrase current, out Phrase next)
        {
            int lo = 0, hi = Phrases.Count;
            while (lo < hi)
            {
                int mid = (lo+hi)/2;
                if (Phrases[mid].End <= time) lo = mid+1;
                else hi = mid;
            }
            current = default;
            if (lo < Phrases.Count && Phrases[lo].Start <= time) current = Phrases[lo++];
            next = lo < Phrases.Count ? Phrases[lo] : default;
        }
    }
}
