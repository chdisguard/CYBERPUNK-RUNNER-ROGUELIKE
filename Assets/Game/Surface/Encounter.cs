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
        readonly Balance rules;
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

        public bool LowCeiling=>(Plan.Main==Roof || Plan.Main==Rail) && Actors[0].Active && !Actors[0].Gone && Mathf.Abs(Actors[0].X-X)<14;
        public bool Idle=>Actors[0].Waiting;
        public bool Resume(float now,Pattern task)
        {
            var a=Actors[0];
            if(a.Gone || (a.Type!=Shell && a.Type!=Cop))return false;
            if(!Idle && now-Start-a.AttackStart<(a.Type==Cop?10:Plan.Contact+1))
            {
                queued=task;
                return true;
            }
            if(a.Type==Shell)task=new Pattern(Shell,task.Meter,rules,Plan.Anchor,Plan.Height,task.Contact,task.Count);
            Plan=task;
            a.AttackStart=now-Start;
            a.Waiting=a.Resolved=false;
            return true;
        }

        Actor Add(Kind type,float start,int slot=0)
        {
            var a = new Actor(type,start,rules,slot);
            Actors.Add(a);
            return a;
        }

        public Actor FindHit(Runner hero,ref float nearest)
        {
            Vector2 start=SurfaceView.ScreenPoint(hero.Center);
            Vector2 dir=(hero.Aim-start).normalized;
            Actor result=null;
            foreach(var a in Actors)
            {
                if(!a.Active || a.Gone || a.Type>=Bolt || a.Broken || a.Falling)continue;
                Vector2 delta=SurfaceView.ScreenPoint(a.Pos)-start;
                float distance=Vector2.Dot(delta,dir);
                float radius=rules.radius[(int)a.Type];
                if(distance<=0 || distance>=nearest || (delta-distance*dir).sqrMagnitude>radius*radius)continue;
                nearest=distance;result=a;
            }
            return result;
        }

        public void Shoot(Runner hero)
        {
            float reach=650;
            Strike(hero,FindHit(hero,ref reach));
        }

        public static void Strike(Runner hero,Actor target)
        {
            if(target==null)return;
            hero.Impact=SurfaceView.ScreenPoint(target.Pos);
            target.HitUntil = hero.Now + .16f;
            switch (target.Type)
            {
                case Cop:
                    target.OpenUntil = target.Age + .8f;
                    if (target.Y < Floor-16)
                    {
                        target.Leaping=false; target.Resolved=false; target.Falling = true;
                        target.FallY = target.Y;
                        target.Next = target.Age;
                    }
                    break;
                case Shell when !target.Open: break;
                case Car: target.Broken = true; break;
                case Truck:
                    if ((target.Health-=hero.Power) <= 0) target.Broken = true;
                    break;
                default: target.Hit(hero); break;
            }
        }

        public void Tick(float beat, Runner hero)
        {
            Time = beat - Start;
            for (int i=0;i<Actors.Count;i++)
            {
                var a = Actors[i];
                if (a.Gone || Time < a.Start) continue;
                a.Active = true;
                a.Age = Time - a.Start;
                if(a.Type<Bolt && a.Type!=Shell && a.Type!=Cop && a.Age>=Plan.Length)
                {a.Gone=true;continue;}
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
        bool VoidAt(float x)
        {
            if(Neighbours!=null) foreach(var other in Neighbours)
                if(other!=this && other.LocalHole(x))return true;
            return LocalHole(x);
        }

        bool LocalHole(float x)
        {
            foreach (var g in Actors)
                if (g.Type == Gap || g.Type == Pit)
                {
                    float d=Road.Pixel(x)-Road.Position(Plan.Contact+g.Start-Time,rules);
                    if(d>=-10 && d<Road.HoleEnd(g.Type))return true;
                }
            return false;
        }

        static bool Slash(Actor a, Runner h)
        {
            if (!h.Cutting || a.LastSwing == h.Swing || Mathf.Abs(a.X-X)>32 ||
                Mathf.Abs(a.Y-h.Y)>23) return false;
            a.LastSwing = h.Swing;
            return true;
        }

        static void Set(Actor a,float x,float y) { a.X=x; a.Y=y; }

        void Dive(Actor a,Runner h,Vector2 from,float contact)
        {
            float d = a.Age - contact;
            if (d < -1)
            {
                a.LockY=h.Y;
                a.X+=8*Mathf.SmoothStep(0,1,(d+1.5f)*2);
                return;
            }
            from.x+=8;
            var p = Vector2.LerpUnclamped(from,new Vector2(X,a.LockY),d+1);
            Set(a,p.x,p.y);
            if (Slash(a,h))
            {
                h.Reward(1);
                a.Hit(h,10);
            }
            else if (d>=0)
            {
                if (Mathf.Abs(h.Y-a.LockY)<19) h.Hurt();
                a.Gone=true;
            }
        }

        void Fire(Actor a, int count, float first, float interval, float pause=0, int burst=1)
        {
            while (a.Shots < count)
            {
                float contact = first + interval*a.Shots + pause*(a.Shots/burst);
                if (a.Age < contact-1) break;
                var b = Add(Bolt,a.Start+contact-1);
                b.Origin=a.Pos;
                b.Owner=a;
                b.Target=new Vector2(X,126);
                a.Shots++;
            }
        }

        void Projectile(Actor a, Runner h)
        {
            float t = a.Age;
            if (a.Reflected)
            {
                var end = a.Owner.Gone ? a.Target : a.Owner.Pos;
                var pos = Vector2.Lerp(a.Origin,end,(t-a.Next)*2);
                Set(a,pos.x,pos.y);
                if (t >= a.Next+.5f)
                {
                    if (!a.Owner.Gone) a.Owner.Hit(h);
                    a.Gone=true;
                }
                return;
            }
            var p = Vector2.Lerp(a.Origin,a.Target,t);
            Set(a,p.x,p.y);
            if (Slash(a,h))
            {
                h.Reward(1);
                a.Reflected=true;
                a.Origin=a.Pos;
                a.Target=a.Owner.Pos;
                a.Next=t;
            }
            else if (t>=1)
            {
                if (!h.Sliding && h.Height<28) h.Hurt();
                a.Gone=true;
            }
        }

        void Step(Actor a,Runner h)
        {
            float t=a.Age;
            int m=Plan.Meter;

            float edge=SurfaceView.RightEdge;
            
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
            switch (a.Type)
            {
                case Gap: case Pit: case Roof: case Rail: case Barrier:
                    float roadX=Road.Position(Plan.Contact-t,rules);
                    Set(a,Road.ActorX(roadX),Floor);
                    if (a.Type==Gap || a.Type==Pit)
                    {
                        if (LocalHole(X) && h.Height<5 && !a.Resolved)
                        { h.Hurt(); a.Resolved=true; }
                    }
                    else if (Mathf.Abs(roadX-Road.HeroPixel)<13 &&
                        ((a.Type!=Roof && h.Height<23 && !(a.Type==Rail && h.Sliding)) ||
                        (a.Type==Roof && !h.Sliding))) h.Hurt();
                    a.Gone=roadX+(a.Type==Pit || a.Type==Gap?Road.HoleEnd(a.Type):16)<-8;
                    break;
                case Dart:
                    int k=a.Slot;
                    if (t<k) { a.Active=false; break; }
                    float index=Mathf.Clamp(t-k-1,0,Plan.Count-k-1);
                    float px=Plan.Anchor+index*26;
                    float py=Plan.Height+Mathf.Abs(index-1)*9;
                    Set(a,px,Mathf.Lerp(-68,py,t-k));
                    Dive(a,h,a.Pos,Plan.Contact+k);
                    break;
                case Gunner:
                    Set(a,Plan.Anchor,Mathf.Lerp(-68,Plan.Height,t/m));
                    Fire(a,rules.bursts*2,2*m+1,1,1,2);
                    Dive(a,h,a.Pos,2*m+rules.bursts*3+1);
                    break;
                case Bolt: Projectile(a,h); break;
                case Shell:
                    Armour(a,h);
                    break;
                case Laser:
                    Beam(a,h);
                    break;
                case Car:
                    float travel=(Plan.Contact-t)/Plan.Contact;
                    float carX=Road.HeroPixel+16+travel*(Road.Width+76-Road.HeroPixel-16);
                    Set(a,Road.ActorX(carX),a.Broken?132:Mathf.SmoothStep(76,120,t/2.5f));
                    if (Mathf.Abs(t-3)<.32f && (a.Broken ? h.Height<23 : !h.Sliding)) h.Hurt();
                    break;
                case Bot:
                    float due=Plan.Contact+a.Blocks*m;
                    float x= a.Blocks==0 ? Road.ActorX(Mathf.LerpUnclamped(Road.Width+35,Road.HeroPixel,t/due))-X :
                        Mathf.Min((due-t)*85,(t-due+m)*110);
                    Set(a,X+x,Floor-10);
                    if (!a.Resolved && t>=due-.42f && Slash(a,h))
                    {
                        a.Hit(h); h.Reward(1); a.Blocks++;
                    }
                    else if (t>=due && !a.Resolved)
                    {
                        if (h.Height<20) h.Hurt();
                        a.Resolved=true;
                    }
                    break;
                case Ninja:
                    float approach=Mathf.Clamp01(t/rules.ninjaApproach);
                    float ninjaX=Mathf.Lerp(Road.Width+42,Road.HeroPixel+22,approach*(2-approach));
                    Set(a,Road.ActorX(ninjaX)-Mathf.Max(0,t-3.65f)*70,Floor-15);
                    if (Slash(a,h))
                    {
                        a.HitUntil=h.Now+.18f;
                        if (++a.Blocks>3) { a.Hit(h); h.Reward(1); }
                    }
                    if (!a.Gone && t>=4 && !a.Resolved)
                    {
                        if (h.Height<30) h.Hurt();
                        a.Resolved=true;
                    }
                    break;
                case Bike:
                    Set(a,Mathf.Min(244,X+(t-2)*144)-Mathf.Max(0,t-12)*250,Floor-18);
                    if (t>=2 && !a.Resolved)
                    {
                        if (h.Height<31) h.Hurt();
                        a.Resolved=true;
                    }
                    if (Mathf.Abs(t-2)<.22f && h.Jumping && h.Cutting && a.LastSwing==0)
                    { a.LastSwing=h.Swing; a.Hit(h); h.Reward(1); }
                    if (!a.Gone) Fire(a,6,5,1,1,3);
                    break;
                case Truck:
                    Set(a,Mathf.Min(246,X+12+(4-t)*145)+Mathf.Max(0,1-t)*(edge-220),119);
                    if (!a.Broken && t>=3 && t<=4.16f && !h.Sliding && h.Height<26) h.Hurt();
                    if (t>=3.8f && t<4.2f && !a.Broken && h.Cutting && (h.Sliding || h.Height>25))
                    {
                        h.Reward(rules.magazineBonus);
                        if (h.Sliding) a.Hit(h,10);
                        else a.Broken=true;
                    }
                    break;
                case Turret:
                    Set(a,258-50*Mathf.Max(0,t-Plan.Contact+2)+Mathf.Max(0,1-t)*(edge-230),Floor-13);
                    Fire(a,2,Plan.Contact,1);
                    if (Slash(a,h)) { a.Hit(h); h.Reward(1); }
                    break;
                case Cop: Pursue(a,h); break;
            }
            if ((a.Type==Bot || a.Type==Bike || a.Type==Ninja || a.Type==Turret || a.Type==Truck) &&
                !a.Gone && VoidAt(a.X))
            { a.Falling=true; a.Next=t; a.FallY=a.Y; a.Resolved=true; }
        }

        void Beam(Actor a,Runner h)
        {
            float t=a.Age;
            Set(a,X+20,Mathf.Lerp(-70,83,Mathf.SmoothStep(0,1,t)));
            a.Origin=SurfaceView.ScreenPoint(a.Pos)+Vector2.up*8;
            var center=SurfaceView.ScreenPoint(h.Center);
            if(!a.Resolved)a.Target=center;
            if(t>=Plan.Contact-.55f && Slash(a,h))
            { a.Hit(h,3);h.Reward(1);return; }
            if(t<Plan.Contact || t>=Plan.Contact+.45f)return;
            a.Resolved=true;
            Vector2 dir=(a.Target-a.Origin).normalized;
            var box=new Bounds(center,new Vector3(14,h.Sliding?11:26,2));
            if(box.IntersectRay(new Ray(a.Origin,dir)))h.Hurt();
        }

        void Armour(Actor a,Runner h)
        {
            float t=a.AttackAge;
            float u=Mathf.Clamp01(1-Mathf.Abs(t-Plan.Contact));
            float entrance=a.AttackStart==0?1-Mathf.SmoothStep(0,1,a.Age):0;
            Set(a,Mathf.Lerp(Plan.Anchor+entrance*SurfaceView.RightEdge,X,u),
                Mathf.Lerp(Plan.Height,126,u));
            Vector2 toward=SurfaceView.ScreenPoint(h.Center)-SurfaceView.ScreenPoint(a.Pos);
            float face=Mathf.Atan2(-toward.y,toward.x)*Mathf.Rad2Deg;
            float phase=a.Age*360/Plan.Meter+360*Mathf.SmoothStep(0,1,t-Plan.Contact+1);
            if(a.Age<a.OpenUntil)
            {
                a.Angle=Mathf.LerpAngle(a.TurnFrom,face+180,(rules.exposeBeats-a.OpenUntil+a.Age)/.16f);
                a.SpinOffset=a.Angle-phase;
            }
            else a.Angle=phase+a.SpinOffset;
            a.Open=Mathf.Abs(Mathf.DeltaAngle(face,a.Angle))>90;
            if(!a.Resolved && Slash(a,h))
            {
                a.Hit(h);h.Reward(1);
                a.TurnFrom=a.Angle;
                a.OpenUntil=a.Age+rules.exposeBeats;
                a.Resolved=true;
            }
            if(t>=Plan.Contact && !a.Resolved)
            {
                if(!h.Sliding && h.Height<26)h.Hurt();
                a.Resolved=true;
            }
            if(t>=Plan.Contact+1)a.Waiting=true;
        }

        void Pursue(Actor a,Runner h)
        {
            float t=a.AttackAge;
            int phase=Mathf.Clamp(Mathf.FloorToInt((t+1.5f)/3),0,3);
            float d=t-3*phase;
            bool high=phase%2==1;
            float side=high ? 1 : -1;
            float x=a.Age<rules.copApproach
                ?Mathf.SmoothStep(Road.ActorX(-47),X-23,a.Age/rules.copApproach)
                :X+side*Mathf.Clamp(d*80,-23,23);
            if(a.AttackStart>0 && t<1)x=Mathf.Lerp(X+23,X-23,t);
            float lift=high?31*Mathf.Clamp01(1-Mathf.Abs(d)):0;
            if(!a.Leaping && VoidAt(x+25) && a.Age>=a.OpenUntil)
            {a.Leaping=true;a.LeapStart=a.Age;}
            if(a.Leaping)
            {
                float f=(a.Age-a.LeapStart)/1.95f;
                lift=Mathf.Max(lift,184*f*(1-f));
                if(f>=1)a.Leaping=false;
            }
            Set(a,x,Floor-16-(a.Age<a.OpenUntil?0:lift));
            if(a.Y>=Floor-16 && VoidAt(x))
            {a.Falling=a.Resolved=true;a.Next=a.Age;a.FallY=a.Y;return;}
            if(d<-.3f)a.Resolved=false;
            if(phase>0 && d>=0 && !a.Resolved)
            {
                if(!a.Leaping && a.Age>=a.OpenUntil && (high?!h.Sliding:h.Height<26))h.Hurt();
                a.Resolved=true;
            }
            if(a.Blocks!=phase){a.Blocks=phase;a.Shots=0;}
            if(a.Shots<3 && Mathf.Abs(d)>.29f && a.Age>=a.OpenUntil && Slash(a,h))
            {a.Shots++;a.Hit(h);h.Reward(1);}
            if(t>=10)a.Waiting=true;
        }
    }
}
