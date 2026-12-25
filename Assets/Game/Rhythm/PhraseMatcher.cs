using System;
using System.Collections.Generic;

namespace Neon.Rhythm
{
    internal static class PhraseMatcher
    {
        // Beat-synchronous harmonic and treble profiles keep dynamics out of identity.
        sealed class Slice
        {
            readonly float[] harmony = new float[12], lead = new float[12];
            public Slice(List<SoundFrame> frames, int from, int to)
            {
                for (int i = Math.Max(0,from); i < Math.Min(to,frames.Count); i++)
                {
                    if (frames[i].Energy < .0005f) continue;
                    for (int j = 0; j < 12; j++)
                    {
                        harmony[j] += frames[i].Chroma[j];
                        lead[j] += frames[i].Lead[j];
                    }
                }
                SoundFrame.Unit(harmony);
                SoundFrame.Unit(lead);
            }

            public float Similarity(Slice b)
            {
                float chord = 0, melody = 0, strength = 0;
                for (int j = 0; j < 12; j++)
                {
                    chord += harmony[j]*b.harmony[j];
                    melody += lead[j]*b.lead[j];
                    strength += lead[j]*b.lead[j] + lead[j]*lead[j] + b.lead[j]*b.lead[j];
                }
                return strength == 0 ? chord : .42f*chord + .58f*melody;
            }
        }

        public static List<Phrase> Find(List<SoundFrame> frames, double dt, double length,
            double first, double bar, int meter, int minBars, int maxBars, float threshold, TrackTempo timeline=null)
        {
            var result = new List<Phrase>();
            double Time(double bars)=>timeline?.Seconds(bars*meter)??(first+bar*bars);
            int count=(int)Math.Floor((timeline!=null?timeline.Beat(length)/meter:(length-first)/bar)+.001);
            if (count < 2*minBars) return result;
            int resolution = meter*2;
            var slices = new Slice[count*resolution];
            int Frame(int i) => (int)Math.Round(Time((double)i/resolution)/dt);
            for (int i = 0; i < slices.Length; i++)
                slices[i] = new Slice(frames,Frame(i),Frame(i+1));

            float Score(int a, int b)
            {
                float sum = 0;
                for (int k = 0; k < resolution; k++)
                    sum += slices[a*resolution+k].Similarity(slices[b*resolution+k]);
                return Math.Min(1,sum/resolution);
            }

            var taken = new bool[count];
            int id = 0;
            for (int a = 0; a <= count-2*minBars; a++)
            {
                if (taken[a]) continue;
                int span = 0;
                // Follow diagonals in the self-similarity matrix. End at gaps,
                // structural changes, or the start of the next occurrence.
                for (int b = a+minBars; b <= count-minBars; b++)
                {
                    if (taken[b]) continue;
                    int n = 0;
                    while (n < maxBars && a+n < b && b+n < count &&
                           !taken[a+n] && !taken[b+n] && Score(a+n,b+n) >= threshold)
                    {
                        if (n >= minBars && Score(a+n-1,a+n) < threshold*.7f &&
                            Score(b+n-1,b+n) < threshold*.7f) break;
                        n++;
                    }
                    if (n < minBars) continue;
                    span = n;
                    break;
                }
                if (span == 0) continue;
                // Reject a sustained pitch or one unchanging harmonic texture.
                bool changes = false;
                for (int k = 1; k < span*resolution; k++)
                    if (slices[a*resolution].Similarity(slices[a*resolution+k]) < .88f)
                        { changes = true; break; }
                if (!changes) continue;
                int occurrence = 0;
                for (int b = a; b+span <= count; b++)
                {
                    float total = 0;
                    int j = 0;
                    for (; j < span && !taken[b+j]; j++)
                    {
                        float score = b == a ? 1 : Score(a+j,b+j);
                        if (score < threshold) break;
                        total += score;
                    }
                    if (j != span) continue;
                    result.Add(new Phrase(Time(b), Math.Min(length,Time(b+span)),
                        id+1, ++occurrence,total/span));
                    for (int k = b; k < b+span; k++) taken[k] = true;
                    b += span-1;
                }
                id++;
            }
            result.Sort((x,y)=>x.Start.CompareTo(y.Start));
            return result;
        }
    }
}
