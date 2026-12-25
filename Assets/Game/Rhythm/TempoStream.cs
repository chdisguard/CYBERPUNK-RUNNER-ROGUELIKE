using System;
using System.Collections.Generic;

namespace Neon.Rhythm
{
    // One PCM envelope for both mapped and streaming playback.
    public sealed class TempoStream
    {
        readonly TempoAnalyzer analyzer;
        readonly int frames,window,stride;
        readonly double hop,min,max,preferred,threshold;
        readonly List<(double time,double bpm,double phase,double confidence)> estimates=new();
        readonly List<(double time,bool rising)> changes=new();
        readonly List<float> levels=new();
        readonly double contrast;
        internal IReadOnlyList<(double time,bool rising)> Changes=>changes;
        public int Frames=>frames;
        public double Confidence=>analyzer.Confidence;
        public double Bpm=>analyzer.Bpm;
        public double Phase=>analyzer.Phase;
        public double Intensity=>analyzer.Intensity;
        public int Revision=>estimates.Count;
        public double LevelAt(double time)=>levels.Count==0?0:levels[Math.Max(0,Math.Min(levels.Count-1,(int)(time/hop)))];
        public void Preview(double until,ref int marker,RhythmEvents bus)
        {
            while(marker<changes.Count && changes[marker].time<=until)
            {
                var change=changes[marker++];
                bus.Preview(change.time,change.rising);
            }
        }
        int filled;
        double power;


        public TempoStream(int rate,double seconds,double minimum,double maximum,double hint,double confidence,double contrast)
        {
            this.contrast=contrast;
            frames=Math.Max(1,rate/100);
            hop=(double)frames/rate;
            window=(int)Math.Ceiling(seconds/hop);
            stride=Math.Max(1,(int)Math.Round(.5/hop));
            min=minimum;max=maximum;preferred=hint;threshold=confidence;
            analyzer=new TempoAnalyzer(hop,seconds);
        }

        public void Push(float[] pcm,int from,int until,int channels)
        {
            for(int i=from*channels;i<until*channels;i++)
            {
                power+=pcm[i]*pcm[i];
                if(++filled<frames*channels)continue;
                analyzer.Push(Math.Sqrt(power/filled));
                filled=0;power=0;
                int n=analyzer.Samples;
                levels.Add((float)analyzer.Intensity);
                double time=n*hop;
                if(time>3 && (changes.Count==0 || time-changes[changes.Count-1].time>1)
                    && analyzer.Intensity>.001 && (analyzer.Contrast>contrast || analyzer.Contrast<1/contrast))
                    changes.Add((time,analyzer.Contrast>1));
                if(n<window || (n-window)%stride!=0)continue;
                analyzer.Estimate(min,max,preferred);
                estimates.Add(((n-window*.5)*hop,analyzer.Bpm,analyzer.Phase,
                    analyzer.Intensity>.001?analyzer.Confidence:0));
            }
        }


        internal TrackTempo Finish(double first,double bpm,int meter,double duration,bool automatic)
        {
            if(estimates.Count==0 && analyzer.Samples>0)
            {
                analyzer.Estimate(min,max,preferred);
                estimates.Add((0,analyzer.Bpm,analyzer.Phase,analyzer.Confidence));
            }
            return new TrackTempo(estimates,hop*stride,automatic?threshold:double.PositiveInfinity,
                first,bpm,meter,duration);
        }
    }
}
