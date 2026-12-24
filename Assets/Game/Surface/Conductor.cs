using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    public readonly struct Pattern
    {
        public readonly Kind Main;
        public readonly int Meter,Count,Length,Contact;
        public readonly float Anchor,Height;
        public Pattern(Kind kind,int meter,Balance b,float x,float y,int contact,int count)
        {
            Main=kind;Meter=meter;Count=count;Anchor=x;Height=y;Contact=contact;
            Length=kind switch
            {
                Dart=>contact+count+1,Gunner=>2*meter+b.bursts*3+2,
                Shell=>contact+2,Laser=>5,Car=>6,Bot=>contact+2*meter+3,
                Ninja=>7,Bike=>14,Truck=>6,Turret=>contact+5,Cop=>11,_=>5
            };
        }
    }

    // One score per phrase. Alternate casts keep the same response windows.
    public sealed class Conductor
    {
        enum Answer { Jump, Slide, Deflect, Pair, Precision, Terrain, Overhead, Chase, Volley, Pass, Swarm }
        // A precision cue reserves a charge and a shot before either opponent can attack.
        // On a full magazine the charge input becomes the first shot instead.
        readonly struct Cue
        {
            public readonly Pattern A,B;
            public readonly bool Precision;
            public Cue(Pattern a,Pattern b,bool precision){A=a;B=b;Precision=precision;}
        }
        // Both casts are authored at once. Empty slots are part of the score.
        sealed class Phrase
        {
            public readonly Dictionary<int,Cue> slots=new();
            public int enemies,unchanged,pass;
            public bool AllowSolo=>5*(unchanged+1)<=enemies+1;

            public void Record(int offset,Cue cue)
            {
                slots[offset]=cue;
                if(cue.A.Length==0 || cue.A.Main>=Bolt)return;
                enemies++;
                if(cue.A.Main==cue.B.Main)unchanged++;
            }
        }

        readonly Dictionary<int,Phrase> phrases=new();
        int currentId,previousOffset=int.MinValue;
        readonly HashSet<int> busy=new();
        readonly System.Random random;
        readonly Balance balance;
        readonly int meter;
        readonly SurfacePacing.Mode profile;
        int previous=-20,lastSpecial=-20,shellReady,copReady;
        Answer last;
        public Conductor(Balance rules,int beatsPerBar,SurfacePacing.Mode difficulty,int seed)
        {
            balance=rules;meter=Mathf.Max(1,beatsPerBar);profile=difficulty;
            random=new System.Random(seed);
        }

        float Range(Vector2 limits)=>Mathf.Lerp(limits.x,limits.y,(float)random.NextDouble());

        Cue Compose(Answer action)
        {
            Kind a,b;
            int beat=2,n=balance.swarm;
            switch(action)
            {
                case Answer.Jump:a=Bot;b=Ninja;beat=4;break;
                case Answer.Slide:a=Car;b=Truck;beat=3;break;
                case Answer.Deflect:a=Shell;b=Bot;break;
                case Answer.Precision:a=Ninja;b=Turret;beat=4;break;
                case Answer.Pair:a=Turret;b=Dart;n=2;beat=meter+3;break;
                case Answer.Overhead:a=b=Laser;beat=4;break;
                case Answer.Chase:a=b=Cop;beat=3;break;
                case Answer.Volley:a=b=Gunner;beat=2*meter+1;break;
                case Answer.Pass:a=b=Bike;break;
                case Answer.Swarm:a=b=Dart;beat=meter+n+1;break;
                default:
                    a=b=(Kind)random.Next((int)Barrier,(int)Pit+1);
                    // Quantize the contact, never the road velocity. Leave an extra
                    // half beat outside the camera for the first simulation frame.
                    beat=Road.Lead(balance);
                    break;
            }
            float x=Range(a==Shell?balance.shellRange:a==Gunner?balance.gunnerRange:balance.dartRange);
            float y=Range(balance.flightHeight);
            var first=new Pattern(a,meter,balance,x,y,beat,n);
            var second=new Pattern(b,meter,balance,x,y,beat,n);
            bool precision=action==Answer.Precision;
            return random.Next(2)==0?new Cue(first,second,precision):new Cue(second,first,precision);
        }

        // Include failure paths for a missed shot and the full duration of each hold.
        IEnumerable<int> Hits(Pattern p)
        {
            yield return p.Contact;
            switch(p.Main)
            {
                case Dart:for(int i=1;i<p.Count;i++)yield return p.Contact+i;break;
                case Turret:case Truck:case Pit:yield return p.Contact+1;break;
                case Cop:yield return 6;yield return 9;break;
                case Bike:for(int i=0;i<6;i++)yield return 5+i+i/3;break;
                case Gunner:
                    for(int i=1;i<balance.bursts*2;i++)yield return p.Contact+i+i/2;
                    yield return p.Length-1;break;
            }
        }

        bool Crosses(Pattern p,int offset,int cycle)
        {
            foreach(int hit in Hits(p))if(offset+hit>cycle)return true;
            return false;
        }

        bool Fits(Pattern p,int now,List<Encounter> live)
        {
            foreach(var e in live)
            {
                var old=e.Plan.Main;
                if(old==p.Main && !e.Idle && !e.Actors[0].Gone)return false;
                if(e.Idle)
                {
                    if(old==Shell && p.Main<=Gunner && Mathf.Abs(e.Actors[0].X-p.Anchor)<42)return false;
                    continue;
                }
                if(old<=Gunner && p.Main<=Gunner && Mathf.Abs(e.Plan.Anchor-p.Anchor)<54)return false;
                if(old>=Car && old<=Turret && p.Main>=Gap)return false;
                if(old>=Gap && p.Main>=Car && p.Main<=Turret)return false;
            }
            foreach(int hit in Hits(p))
                for(int d=-1;d<=1;d++)
                    if(busy.Contains(now+hit+d))return false;
            return true;
        }

        public Pattern Next(int now,int id,int offset,float drive,float bpm,MusicMap map,
            double seconds,float confidence,List<Encounter> live,int cycle=0)
        {
            busy.Remove(now-4);
            if(!phrases.TryGetValue(id,out var phrase))
            {
                phrase=new Phrase();
                phrases.Add(id,phrase);
            }
            else if((id>0 && currentId!=id) || offset<=previousOffset && currentId==id || id<0 && offset==0)phrase.pass++;
            currentId=id;
            previousOffset=offset;

            if(!phrase.slots.TryGetValue(offset,out var cue))
            {
                if(phrase.pass!=0 && id>0)return default;
                float load=Mathf.Clamp01(.68f*drive+profile.load+balance.pressure-.62f-
                    Mathf.Max(0,bpm-155)/350);
                int gap=Mathf.RoundToInt(Mathf.Lerp(5,1,load));
                int active=0;
                foreach(var e in live)if(!e.Idle && !e.Actors[0].Gone)active++;
                if(active<Mathf.Min(profile.simultaneous,load>.68f?3:2) && (active==0 || now-previous>=gap))
                {
                    bool special=phrase.AllowSolo && now-lastSpecial>=meter;
                    float best=float.NegativeInfinity;
                    for(var action=Answer.Jump;action<=Answer.Swarm;action++)
                    {
                        if(action>Answer.Terrain && !special)continue;
                        if(action==Answer.Precision && (busy.Contains(now) || busy.Contains(now+1)
                            || busy.Contains(now+2) || busy.Contains(now+3) || balance.shotBeats>1))continue;
                        var option=Compose(action);
                        if(option.A.Main<Bolt && option.A.Main==option.B.Main && !phrase.AllowSolo)continue;
                        // Keep the last compulsory response clear of the next cycle's opening.
                        // Actors may still be on screen when the next phrase begins.
                        if(cycle>0 && (Crosses(option.A,offset,cycle)||Crosses(option.B,offset,cycle)))continue;
                        // Both arrangements must leave a pursuer ready for its next cue.
                        if((option.A.Main==Shell || option.B.Main==Shell) && now<shellReady)continue;
                        if(option.A.Main==Cop && now<copReady)continue;
                        if(!Fits(option.A,now,live)||!Fits(option.B,now,live))continue;
                        float score=(float)random.NextDouble()-(last==action?.7f:0);
                        if(action==Answer.Terrain)score+=.15f-load*.3f;
                        if(action>Answer.Terrain)score+=1.2f;
                        foreach(var actor in live)
                            if(actor.Idle && (option.A.Main==actor.Plan.Main || option.B.Main==actor.Plan.Main))
                                score+=Mathf.Min(1.6f,.08f*actor.Actors[0].AttackAge);
                        if(action==Answer.Pair || action==Answer.Volley)score+=load-.5f;
                        if(map!=null)
                        {
                            double at=seconds+option.A.Contact*60/bpm;
                            var mood=map.Evaluate(at);
                            var pulse=map.DynamicsAt(at,MusicWindow.Beat);
                            score+=(.5f+.5f*Mathf.Clamp01(confidence))*
                                ((action<=Answer.Slide?mood.Bass:mood.Attack)+
                                .35f*mood.Tension+.2f*Mathf.Clamp01(pulse.Variation));
                        }
                        if(score<=best)continue;
                        best=score;cue=option;
                    }
                }
                phrase.Record(offset,cue);
            }
            var plan=(phrase.pass&1)==0?cue.A:cue.B;
            if(plan.Length==0)return default;
            if(cue.A.Main==Shell || cue.B.Main==Shell)shellReady=now+4;
            if(cue.A.Main==Cop)copReady=now+11;
            if(plan.Main<Bolt && cue.A.Main==cue.B.Main)lastSpecial=now;
            previous=now;
            last=plan.Main>=Barrier?Answer.Terrain:plan.Main==Dart||plan.Main==Turret?
                Answer.Pair:plan.Contact==4?Answer.Jump:plan.Contact==3?Answer.Slide:Answer.Deflect;
            if(cue.Precision){busy.Add(now+1);busy.Add(now+2);}
            foreach(int hit in Hits(cue.A))busy.Add(now+hit);
            foreach(int hit in Hits(cue.B))busy.Add(now+hit);
            return plan;
        }
    }
}
