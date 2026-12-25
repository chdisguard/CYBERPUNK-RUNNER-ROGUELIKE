using System;
using System.Collections.Generic;

namespace Neon.Rhythm
{
    // Record the existing BeatGrid clock against rolling TempoAnalyzer estimates.
    // Playback and the director read the same timestamps, including bar corrections.
    public sealed class TrackTempo
    {
        readonly List<double> beats=new();
        readonly List<(double time,double bpm,double phase,double confidence)> estimates;
        readonly double spacing;
        public double First=>beats[0];

        internal TrackTempo(List<(double time,double bpm,double phase,double confidence)> estimates,
            double spacing,double threshold,double first,double bpm,int meter,double duration)
        {
            this.spacing=spacing;
            this.estimates=estimates;
            if(estimates.Count>0 && estimates[0].confidence>=threshold && estimates[0].bpm>0)
            {
                first=estimates[0].phase;
                bpm=estimates[0].bpm;
            }
            var clock=new BeatGrid(first,bpm,meter,1);
            clock.Tick+=p=>beats.Add(p.Seconds);
            int index=0;
            while(beats.Count<2 || beats[beats.Count-1]<duration)
            {
                double next=clock.NextSeconds;
                if(beats.Count%meter==0 && estimates.Count>0)
                {
                    double center=next+.5*meter*60/clock.Bpm;
                    while(index+1<estimates.Count && estimates[index+1].time<=center)index++;
                    var local=estimates[index];
                    if(local.confidence>=threshold && local.bpm>0)
                    {
                        double ratio=local.bpm/clock.TargetBpm;
                        // Require adjacent windows to agree on abrupt tempo shifts.
                        var follow=estimates[Math.Min(index+1,estimates.Count-1)];
                        if(Math.Abs(ratio-1)<.09 || (follow.confidence>=threshold &&
                            Math.Abs(follow.bpm/local.bpm-1)<.045))
                            clock.Follow(local.bpm,local.phase);
                    }
                }
                clock.Advance(next);
            }
        }

        public double Seconds(double beat)
        {
            int i=Math.Max(0,Math.Min(beats.Count-2,(int)Math.Floor(beat)));
            return beats[i]+(beat-i)*(beats[i+1]-beats[i]);
        }

        public double Beat(double time)
        {
            int i=beats.BinarySearch(time);
            if(i>=0)return i;
            i=Math.Max(0,Math.Min(beats.Count-2,~i-1));
            return i+(time-beats[i])/(beats[i+1]-beats[i]);
        }

        public double ConfidenceAt(double seconds)
        {
            if(estimates.Count==0)return 0;
            int index=(int)Math.Round((seconds-estimates[0].time)/spacing);
            return estimates[Math.Max(0,Math.Min(estimates.Count-1,index))].confidence;
        }
    }
}
