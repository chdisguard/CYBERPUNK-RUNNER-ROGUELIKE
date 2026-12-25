using System.Collections.Generic;
using UnityEngine;
using static Neon.Surface.Kind;
using static Neon.Surface.Runner;

namespace Neon.Surface
{
    // Coordinates in reference pixels, time in beats relative to the pattern.
    public sealed class Encounter
    {
        public readonly List<Actor> Actors = new List<Actor>();
        public Pattern Plan;
        public readonly float Start;
        internal readonly Balance rules;
        internal delegate void Behavior(Encounter encounter,Actor actor,Runner hero);
        static Behavior Select(Kind type)=>type switch
        {
            Dart => AirUnits.MoveDart,
            Gunner => AirUnits.MoveGunner,
            Laser => AirUnits.Beam,
            Shell => AirUnits.Armour,
            Car => AirUnits.MoveCar,
            Bot => StreetUnits.MoveBot,
            Ninja => StreetUnits.MoveNinja,
            Bike => StreetUnits.MoveBike,
            Truck => StreetUnits.MoveTruck,
            Turret => StreetUnits.MoveTurret,
            Cop => StreetUnits.Pursue,
            Gap or Pit or Roof or PulseLaser or Barrier => Hazards.Terrain,
            Bolt => Hazards.Projectile,
            _=>throw new System.ArgumentOutOfRangeException(nameof(type))
        };
        Pattern queued;
        public List<Encounter> Neighbours;
        public float Time { get; private set; }

        public Encounter(Pattern plan, float start, Balance balance)
        {
            Plan = plan;
            Start = start;
            rules = balance;
            for (int i=0; i<(plan.Main == Dart ? plan.Count : 1); i++)
                Add(plan.Main,0,i);
            
            
        }

        public bool LowCeiling=>Plan.Main==Roof && Actors[0].Active && !Actors[0].Gone && Mathf.Abs(Actors[0].X-X)<14;
        public bool Idle=>Actors[0].Waiting;
        public bool Resume(float now,Pattern task)
        {
            var a=Actors[0];
            if(a.Gone || (a.Type!=Shell && a.Type!=Cop))return false;
            if(!Idle && (a.Type==Cop || now-Start-a.AttackStart<Plan.Contact+1))
            {
                queued=task;
                return true;
            }
            if(a.Type==Shell)task=new Pattern(Shell,task.Meter,rules,Plan.Anchor,Plan.Height,task.Contact,task.Count);
            Plan=task;
            if(a.Type==Cop)
            {
                a.FromFront=a.X>X;
                a.PatrolStart=0;
                a.ResumeX=Road.Pixel(a.X)-Road.HeroPixel;
                a.Phase=Actor.CopState.Enter;
                a.Passes=0;
            }
            a.AttackStart=now-Start;
            a.Waiting=a.Resolved=false;
            return true;
        }

        Actor Add(Kind type,float start,int slot=0)
        {
            var a = new Actor(type,start,rules,slot);
            a.Behavior=Select(type);
            Actors.Add(a);
            return a;
        }

        public Actor FindHit(Runner hero,ref float nearest)
        {
            Vector2 start=StageSpace.ScreenPoint(hero.Center);
            Vector2 dir=(hero.Aim-start).normalized;
            Actor result=null;
            foreach(var a in Actors)
            {
                if(!a.Active || a.Gone || a.Type>=Bolt || a.Broken || a.Falling)continue;
                Vector2 delta=StageSpace.ScreenPoint(a.Pos)-start;
                float distance=Vector2.Dot(delta,dir);
                float radius=rules.radius[(int)a.Type];
                if(distance<=0 || distance>=nearest || (delta-distance*dir).sqrMagnitude>radius*radius)continue;
                nearest=distance;result=a;
            }
            return result;
        }

        public static void ResolveShot(Runner hero,List<Encounter> waves)
        {
            float reach=650;
            Actor selected=null;
            foreach(var wave in waves)selected=wave.FindHit(hero,ref reach)??selected;
            Strike(hero,selected);
        }

        public static void Strike(Runner hero,Actor target)
        {
            if(target==null)return;
            hero.Impact=StageSpace.ScreenPoint(target.Pos);
            if(target.Type==Cop || target.Type==Truck || target.Type==Car || target.Type==Shell && !target.Open)target.Impact(hero);
            switch (target.Type)
            {
                case Cop:
                    target.OpenUntil = target.Age + .8f;
                    target.Waiting=false;
                    target.Phase=Actor.CopState.Stunned;
                    if (target.Y < Floor-16)
                    {
                        target.Phase=Actor.CopState.Fall;
                        target.Leaping=false; target.Resolved=false; target.Falling = true;
                        target.FallY = target.Y;
                        target.Next = target.Age;
                    }
                    break;
                case Shell when !target.Open: break;
                case Car:
                    target.Broken=true;
                    target.CrashAt=target.Age;
                    target.CrashX=Road.Pixel(target.X);
                    target.CrashY=target.Y;
                    break;
                case Truck:
                    if ((target.Health-=hero.Power) <= 0) target.Broken = true;
                    break;
                default: target.Hit(hero); break;
            }
        }

        public void Tick(float beat, Runner hero, bool intermediate=false)
        {
            Time = beat - Start;
            for (int i=0;i<Actors.Count;i++)
            {
                var a = Actors[i];
                if (a.Gone || Time < a.Start) continue;
                if(a.Retiring)
                {
                    a.X-=Mathf.Max(0,Time-a.Start-a.Age)*170;
                    a.Age=Time-a.Start;
                    if(a.X< -80)a.Gone=true;
                    continue;
                }
                a.Active = true;
                a.Age = Time - a.Start;
                if(a.Type<Bolt && a.Type!=Shell && a.Type!=Cop && a.Type!=Car && a.Age>=Plan.Length)
                {a.Gone=true;continue;}
                // Resolve an arrival in the input frame after processing this frame's press.
                if(intermediate && !a.Resolved &&
                    (((a.Type==Laser || a.Type==PulseLaser) && a.Age>=Plan.Contact) ||
                     (a.Type==Car && !a.Broken && Road.Distance(beat,Start+a.Start+Plan.Contact,rules)*rules.carSpeed<=32) ||
                     (a.Type==Dart && !Plan.Bonus && a.Age>=Plan.DartContact(a.Slot))))continue;
                if(intermediate && a.Type==Bolt && !a.Reflected && Time>=a.Next)continue;
                Step(a,hero);
                if(a.Waiting && queued.Length>0 && !a.Gone)
                {
                    var next=queued;
                    queued=default;
                    Resume(beat,next);
                }
            }
        }

        // All ground units lose support over the same moving interval.
        internal bool VoidAt(float x)
        {
            if(Neighbours!=null) foreach(var other in Neighbours)
                if(other!=this && other.LocalHole(x))return true;
            return LocalHole(x);
        }

        internal bool LocalHole(float x)
        {
            foreach (var g in Actors)
                if (g.Type == Gap || g.Type == Pit)
                {
                    float d=Road.Pixel(x)-Road.Position(Start+Time,Start+Plan.Contact+g.Start,rules);
                    if(d>=-10 && d<Road.HoleEnd(g.Type))return true;
                }
            return false;
        }

        internal static bool Slash(Actor a, Runner h)
        {
            if (!h.Cutting || a.LastSwing == h.Swing || Mathf.Abs(a.X-X)>32 ||
                Mathf.Abs(a.Y-h.Y)>23) return false;
            a.LastSwing = h.Swing;
            return true;
        }

        internal static void Set(Actor a,float x,float y) { a.X=x; a.Y=y; }

        internal void Dive(Actor a,Runner h,Vector2 from,float contact)
        {
            float d = a.Age - contact;
            float flight=Plan.DiveBeats(a.Slot);
            bool dart=a.Type==Dart;
            if (d < -flight)
            {
                a.LockY=h.Y;
                if(!dart)a.X+=8*Mathf.SmoothStep(0,1,(d+flight+.5f)*2);
                return;
            }
            if(!dart)from.x+=8;
            float grace=dart?rules.dartGrace:0;
            float travel=Mathf.Clamp01(1+d/flight);
            float x=Mathf.Lerp(from.x,X,travel);
            // Preserve the full approach into sword range. Slow down only once
            // inside it, reaching the middle of the blade on the scored pulse.
            if(dart && x<X+32)
                x=X+(x-X)*.5f+16*(1-Mathf.Clamp01(d/Mathf.Max(.001f,grace)));
            Set(a,x,Mathf.Lerp(from.y,a.LockY,travel));
            if (Slash(a,h))
            {
                h.Reward(1);
                a.Hit(h,10);
            }
            else if (d>=grace)
            {
                if (Mathf.Abs(h.Y-a.LockY)<19) h.Hurt();
                a.Gone=true;
            }
        }

        internal void Fire(Actor a)
        {
            while(a.Shots<Plan.Shots)
            {
                float arrival=Plan.Arrival(a.Shots);
                float launch=Plan.Windup(0,a.Shots,rules);
                if(a.Age<launch)break;
                var bolt=Add(Bolt,a.Start+launch);
                bolt.Origin=a.Pos;
                bolt.Target=new Vector2(X,126);
                bolt.Owner=a;
                bolt.Next=a.Start+arrival;
                a.Shots++;
            }
        }

        void Step(Actor a,Runner h)
        {
            float t=a.Age;

            
            if (a.Falling)
            {
                float drop=t-a.Next;
                a.Y=a.FallY+drop*drop*320;
                if (a.Y>=Floor-16)
                {
                    if(a.Type==Cop && !VoidAt(a.X) && drop<.55f && VoidAt(a.X+24))
                    {a.Y=Floor-16;return;}
                    if (VoidAt(a.X)) a.Resolved=true;
                    if (!a.Resolved) { a.Falling=false; a.Y=Floor-16; }
                    else if (a.Y>194) a.Hit(h,99);
                }
                return;
            }
            a.Behavior(this,a,h);
            if ((a.Type==Bot || a.Type==Bike || a.Type==Ninja || a.Type==Turret || a.Type==Truck) &&
                !a.Gone && VoidAt(a.X))
            { a.Falling=true; a.Next=t; a.FallY=a.Y; a.Resolved=true; }
        }
    }
}
