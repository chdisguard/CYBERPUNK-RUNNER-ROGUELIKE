using System;
using Neon.Rhythm;
using UnityEngine;

namespace Neon.Surface
{
    internal enum Passage { Normal, Rest, Build, Drop, Peak }

    internal readonly struct Accent
    {
        public readonly float Beat,Load,Heavy,Light,Tempo,Strike,Energy,Attack,Lift;
        public readonly Passage Stage;
        public float Rank=>Mathf.Max(Heavy,Light)+(Stage==Passage.Drop?4:Stage==Passage.Peak?.35f:0);
        public Accent(float beat,float load,float heavy,float light,float tempo,Passage stage,float strike=0,float energy=0,float attack=0,float lift=0)
        {Beat=beat;Load=load;Heavy=heavy;Light=light;Tempo=tempo;Stage=stage;Strike=strike;Energy=energy;Attack=attack;Lift=lift;}
    }

    // Adapter only. Musical measurements and preview markers belong to the rhythm core.
    public sealed class SurfaceScore
    {
        readonly MusicMap map;
        readonly RhythmEvents events;
        readonly bool training;
        readonly int meter;
        readonly SurfacePacing.Direction w;
        public readonly int Division;
        public readonly int End;

        public SurfaceScore(int meter,int division,SurfacePacing.Direction profile)
        {
            w=profile;training=true;this.meter=meter;Division=division;End=int.MaxValue;
        }

        public SurfaceScore(RhythmPlayer music,SurfacePacing.Direction profile,bool training)
        {
            events=music.Events;
            map=events.Map;
            meter=music.Meter;
            this.training=training;
            w=profile;
            Division=Mathf.Max(1,music.Subdivision);
            End=map==null?int.MaxValue:Mathf.Max(1,(int)Math.Ceiling(map.Beat(map.Duration)));
        }

        // Repeated musical phrases keep their IDs. Unmatched sections have unique keys.
        internal int Segment(int start,out int key)
        {
            int length=meter*Mathf.Max(1,w.trainingBars);
            key=training?1:-1-start;
            if(map==null)return training?length:meter;
            map.Locate(map.Seconds(start)+.0001,out var here,out var next);
            if(here.Id>0)
            {
                key=here.Id;
                return Math.Max(1,(int)Math.Round(map.Beat(here.End))-start);
            }
            int until=next.Id>0?(int)Math.Round(map.Beat(next.Start)):End;
            return Mathf.Clamp(until-start,1,length);
        }

        internal Accent Sample(float beat,float fallback,float bpm)
        {
            if(map==null)
            {
                float load=training?.47f+.36f*Mathf.Sin(beat*.13f):fallback;
                float kick=beat%meter==0?1:beat%1==0?.58f:.2f;
                return new Accent(beat,load,kick,beat%1==0?.72f:.3f,bpm,Passage.Normal,kick);
            }
            var at=new MusicMoment(map,beat);
            var m=at.Mood;
            float bar=MusicMoment.Mean(at.Bar);
            float section=MusicMoment.Mean(at.Section);
            float longTerm=MusicMoment.Mean(at.LongTerm);
            float loadValue=w.bar*bar+w.drive*m.Drive+w.tension*m.Tension+w.attack*m.Attack+
                w.energy*m.Energy+w.bass*m.Bass+w.accent*at.Accent+w.contrast*(bar-section)+
                w.longContrast*(section-longTerm)+w.rise*at.Bar.Velocity.Drive+w.bassRise*at.Bar.Velocity.Bass;
            float change=m.Energy-at.Previous.Energy+w.bassChange*(m.Bass-at.Previous.Bass);
            double half=.5/Division;
            int shift=events.EnergyShift(map.Seconds(beat-half),map.Seconds(beat+half));
            bool leading=at.Seconds<events.Intro.UntilSeconds;
            if(leading)
            {
                float left=(float)(map.Beat(events.Intro.UntilSeconds)-beat);
                loadValue*=Mathf.Lerp(1,w.introScale,Mathf.Clamp01(left/Mathf.Max(.1f,events.Intro.HoldBeats)));
            }
            var stage=Passage.Normal;
            if(shift<0 || change< -w.releaseThreshold || m.Drive<w.restDrive)stage=Passage.Rest;
            else if(shift>0 || change>=w.dropThreshold)stage=Passage.Drop;
            else if(at.Bar.Velocity.Tension>0 && at.Bar.Velocity.Drive>0 && bar>section)stage=Passage.Build;
            else if(bar>section+w.releaseThreshold && section>=longTerm)stage=Passage.Peak;

            float baseScore=w.drum*at.Accent+w.stress*m.Tension+w.force*m.Drive+
                w.variation*Mathf.Clamp01(at.Beat.Variation)+
                w.acceleration*Mathf.Clamp(at.Beat.Acceleration.Drive,-1,1)+
                w.transient*Mathf.Clamp(at.Quarter.Velocity.Attack,-1,1);
            float confidence=Mathf.Lerp(w.confidenceFloor,1,at.Confidence);
            float heavy=baseScore+w.color*(m.Bass+w.dark*(1-m.Valence))+w.drop*change;
            float light=baseScore+w.color*(w.bright*m.Brightness+w.attackColor*m.Attack+w.valence*m.Valence)+w.lightDrop*change;
            float localTempo=(float)(60/(map.Seconds(beat+1)-at.Seconds));
            return new Accent(beat,Mathf.Clamp01(loadValue),heavy*confidence,light*confidence,localTempo,stage,at.Accent*confidence,
                m.Energy,m.Attack,at.Beat.Velocity.Drive);
        }
    }
}
