using CopState=Neon.Surface.Actor.CopState;
using UnityEngine;
using static Neon.Surface.Kind;
using static Neon.Surface.Runner;
using static Neon.Surface.Encounter;

namespace Neon.Surface
{
    internal static class StreetUnits
    {
        internal static void MoveBot(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            var m=e.Plan.Meter;
            float due=e.Plan.Contact+a.Blocks*m;
            float x= a.Blocks==0 ? Road.ActorX(Mathf.LerpUnclamped(Road.Width+35,Road.HeroPixel,t/due))-X :
                Mathf.Min((due-t)*85,(t-due+m)*110);
            Set(a,X+x,Floor-10);
            if (!a.Resolved && t>=due-.42f && Slash(a,h))
            {
                a.Hit(h,e.rules.botSwordDamage); h.Reward(1); a.Blocks++;
            }
            else if (t>=due && !a.Resolved)
            {
                if (h.Height<20) h.Hurt();
                a.Resolved=true;
            }
        }

        internal static void MoveNinja(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            float approach=Mathf.Clamp01(t/e.rules.ninjaApproach);
            float ninjaX=Mathf.Lerp(Road.Width+42,Road.HeroPixel+22,approach*(2-approach));
            Set(a,Road.ActorX(ninjaX)-Mathf.Max(0,t-(a.Disarmed?e.Plan.Contact+1.5f:e.Plan.Contact-.35f))*105,Floor-15);
            if (Slash(a,h))
            {
                if(!a.Disarmed)a.Impact(h);
                if(a.Disarmed)
                {
                    a.Hit(h,a.Health);
                    h.Reward(1);
                }
                else
                {
                    a.Disarmed=true;
                    a.Resolved=true;
                    a.HitUntil=h.Now+.3f;
                }
            }
            if (!a.Gone && t>=e.Plan.Contact && !a.Resolved)
            {
                if (h.Height<30) h.Hurt();
                a.Resolved=true;
            }
        }

        internal static void MoveBike(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            Set(a,Mathf.Min(244,X+(t-e.Plan.Contact)*144)-Mathf.Max(0,t-12)*250,Floor-18);
            if (t>=e.Plan.Contact && !a.Resolved)
            {
                if (h.Height<31) h.Hurt();
                a.Resolved=true;
            }
            if (Mathf.Abs(t-e.Plan.Contact)<.22f && h.Jumping && h.Cutting && a.LastSwing==0)
            { a.LastSwing=h.Swing; a.Hit(h); h.Reward(1); }
            if (!a.Gone) e.Fire(a);
        }

        internal static void MoveTruck(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            var edge=StageSpace.RightEdge;
            Set(a,Mathf.Min(246,X+12+(e.Plan.Contact+1-t)*145)+Mathf.Max(0,1-t)*(edge-220),119);
            if (!a.Broken && t>=e.Plan.Contact && t<=e.Plan.BeamEnd && !h.Sliding && h.Height<26) h.Hurt();
            if (t>=e.Plan.Contact+.8f && t<e.Plan.Contact+1.2f && !a.Broken && h.Cutting && (h.Sliding || h.Height>25))
            {
                h.Reward(e.rules.magazineBonus);
                if (h.Sliding) a.Hit(h,10);
                else a.Broken=true;
            }
        }

        internal static void MoveTurret(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            var edge=StageSpace.RightEdge;
            Set(a,258-50*Mathf.Max(0,t-e.Plan.Contact+2)+Mathf.Max(0,1-t)*(edge-230),Floor-13);
            e.Fire(a);
            if (Slash(a,h)) { a.Hit(h); h.Reward(1); }
        }

        internal static void Pursue(Encounter e,Actor a,Runner h)
        {
            var b=e.rules;
            float t=a.AttackAge;
            int side=((a.Passes%2==0)^a.FromFront)?1:-1;
            bool high=a.Passes%2==0;
            float from=side>0?-b.copRear:b.copFront;
            float d=t-e.Plan.Grab(a.Passes);
            float age=t-a.Passes*e.Plan.Contact;
            float x=from,lift=0;
            // Keep the score clock running through a stun. Missed passes never deal late damage.
            if(a.Phase==CopState.Fall || a.Phase==CopState.Stunned)
            {
                if(a.Age<a.OpenUntil)
                {
                    if(e.VoidAt(a.X)){a.Phase=CopState.Fall;a.Falling=a.Resolved=true;a.Next=a.Age;a.FallY=a.Y;return;}
                    if(a.Passes<3 && d>=0)a.Passes++;
                    return;
                }
                a.ResumeX=Road.Pixel(a.X)-Road.HeroPixel;
                a.Phase=CopState.Enter;
                a.PatrolStart=t;
                return;
            }
            if(a.Phase==CopState.Recover && age>=1.32f)
            {
                a.Phase=a.Passes>=3?CopState.Patrol:CopState.Guard;
                a.PatrolStart=t;
            }
            if(a.Passes>=3 && a.Phase!=CopState.Recover)a.Phase=CopState.Patrol;
            if(a.Passes<3 && d>=-b.copWindup)a.Phase=CopState.Dash;
            switch(a.Phase)
            {
                case CopState.Enter:
                    float duration=Mathf.Min(b.copApproach,e.Plan.Contact-b.copWindup);
                    float initial=a.AttackStart==0 && a.PatrolStart==0?-Road.HeroPixel-52:a.ResumeX;
                    x=Mathf.SmoothStep(initial,from,(t-a.PatrolStart)/duration);
                    if(t-a.PatrolStart>=duration)a.Phase=CopState.Guard;
                    break;
                case CopState.Guard:
                    break;
                case CopState.Dash:
                    float u=Mathf.Clamp01(1+d/b.copWindup);
                    x=Mathf.Lerp(from,0,u*u);
                    lift=high?32*Mathf.SmoothStep(0,1,u):6*Mathf.Sin(u*Mathf.PI);
                    break;
                case CopState.Recover:
                    x=age<.32f?Mathf.SmoothStep(0,-side*24,age/.32f):
                        Mathf.SmoothStep(-side*24,from,(age-.82f)/.5f);
                    if(!high)lift=32*(1-Mathf.SmoothStep(0,1,age/.38f));
                    break;
                case CopState.Patrol:
                    a.Waiting=true;
                    float cycle=(t-a.PatrolStart)*2*Mathf.PI/Mathf.Max(1,b.copPatrolBeats);
                    x=from+side*Mathf.Min(b.copPatrolPixels,Mathf.Abs(from)-36)*(.5f-.5f*Mathf.Cos(cycle));
                    break;
            }
            float actorX=Road.ActorX(Road.HeroPixel+x);
            if(!a.Leaping && e.VoidAt(actorX+24) && a.Age>=a.OpenUntil)
            {a.Leaping=true;a.LeapStart=a.Age;}
            if(a.Leaping)
            {
                float f=(a.Age-a.LeapStart)/1.95f;
                lift=Mathf.Max(lift,184*f*(1-f));
                if(f>=1)a.Leaping=false;
            }
            Set(a,actorX,Floor-16-(a.Age<a.OpenUntil?0:lift));
            if(a.Y>=Floor-16 && e.VoidAt(a.X))
            {a.Phase=CopState.Fall;a.Falling=a.Resolved=true;a.Next=a.Age;a.FallY=a.Y;return;}

            if(Slash(a,h))
            {
                a.Hit(h,b.copSwordDamage);
                h.Reward(1);
                if(a.Gone)return;
            }
            if(a.Phase==CopState.Dash && d>=0)
            {
                if(!a.Leaping && a.Age>=a.OpenUntil && (high?!h.Sliding:h.Height<26))h.Hurt();
                a.Passes++;
                a.Phase=CopState.Recover;
            }
        }
    }
}
