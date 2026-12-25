using System;

namespace Neon.Rhythm
{
    // One beat in track coordinates. No knowledge of the game or its difficulty.
    public readonly struct MusicMoment
    {
        public readonly Atmosphere Mood,Previous;
        public readonly Dynamics Quarter,Beat,Bar,Section,LongTerm;
        public readonly float Accent,Confidence;
        public readonly double Seconds;
        public readonly Phrase Phrase,Following;

        public MusicMoment(MusicMap map,double index)
        {
            Seconds=map.Seconds(index);
            Mood=map.Evaluate(Seconds);
            Previous=map.Evaluate(map.Seconds(index-1));
            Accent=map.Accent(Seconds);
            Confidence=(float)(map.timeline?.ConfidenceAt(Seconds)??1);
            Quarter=map.DynamicsAt(Seconds,MusicWindow.QuarterBeat);
            Beat=map.DynamicsAt(Seconds,MusicWindow.Beat);
            Bar=map.DynamicsAt(Seconds,MusicWindow.Bar);
            Section=map.DynamicsAt(Seconds,MusicWindow.FourBars);
            LongTerm=map.DynamicsAt(Seconds,MusicWindow.SixteenBars);
            map.Locate(Seconds+.0001,out var here,out var next);
            Phrase=here;
            Following=next;
        }

        public static float Mean(Dynamics window)=>
            window.DriveIntegral/(float)Math.Max(.001,window.Elapsed);
    }
}
