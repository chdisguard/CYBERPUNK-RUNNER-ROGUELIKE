using UnityEngine;
using static Neon.Surface.Kind;
using static Neon.Surface.Runner;
using static Neon.Surface.Encounter;

namespace Neon.Surface
{
    internal static class AirUnits
    {
        internal static void MoveDart(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            if(e.Plan.Bonus)
            {
                float orbit=Mathf.Clamp(t-1,0,e.rules.bonusOrbitBeats);
                float angle=orbit*Mathf.PI;
                float exit=Mathf.SmoothStep(0,1,(t-1-e.rules.bonusOrbitBeats)/1.5f);
                float y=e.Plan.Height+7*Mathf.Sin(angle);
                Set(a,e.Plan.Anchor+12*Mathf.Cos(angle),Mathf.Lerp(-70,y,Mathf.SmoothStep(0,1,t)*(1-exit)));
                if(exit>=1)a.Gone=true;
                return;
            }
            int k=e.Plan.DartPosition(a.Slot);
            int size=e.Plan.FormationSize;
            // Every actor crosses every waypoint, then dives from the same head.
            float progress=e.Plan.QueuePosition(t)-k;
            if(progress<0){a.Active=false;return;}
            int step=Mathf.Min(size-1,Mathf.FloorToInt(progress));
            float blend=Mathf.SmoothStep(0,1,(progress-step)/Mathf.Clamp(e.rules.dartStepBeats,.35f,1));
            float spacing=Mathf.Min(e.rules.dartSpacing,Mathf.Max(0,Road.Width-28-Road.Pixel(e.Plan.Anchor))/Mathf.Max(1,size-1));
            Vector2 Point(int index)
            {
                float x=Road.ActorX(Road.Pixel(e.Plan.Anchor)+(size-1-Mathf.Max(0,index))*spacing);
                if(index<0)return new Vector2(x,-68);
                return new Vector2(x,e.Plan.Height+(index%2==0?6:-6));
            }
            var position=Vector2.Lerp(Point(step-1),Point(step),blend);
            Set(a,position.x,position.y);
            e.Dive(a,h,a.Pos,e.Plan.DartContact(a.Slot));
        }

        internal static void MoveGunner(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            var m=e.Plan.Meter;
            Set(a,e.Plan.Anchor,Mathf.Lerp(-68,e.Plan.Height,t/m));
            e.Fire(a);
            e.Dive(a,h,a.Pos,e.Plan.FinalDive);
        }

        internal static void Beam(Encounter e,Actor a,Runner h)
        {
            float t=a.Age;
            float exit=Mathf.SmoothStep(0,1,(t-e.Plan.BeamEnd)/.85f);
            Set(a,X+20,Mathf.Lerp(-70,83,Mathf.SmoothStep(0,1,t)*(1-exit)));
            if(t>=e.Plan.BeamEnd+.85f){a.Gone=true;return;}
            a.Origin=StageSpace.ScreenPoint(a.Pos)+Vector2.up*8;
            var center=StageSpace.ScreenPoint(h.Center);
            if(!a.Resolved)a.Target=center;
            if(Slash(a,h))
            { a.Hit(h,a.Health);h.Reward(1);return; }
            if(t<e.Plan.Contact || t>=e.Plan.BeamEnd)return;
            a.Resolved=true;
            Vector2 dir=(a.Target-a.Origin).normalized;
            var box=new Bounds(center,new Vector3(14,h.Sliding?11:26,2));
            if(box.IntersectRay(new Ray(a.Origin,dir)))h.Hurt();
        
        }

        internal static void Armour(Encounter e,Actor a,Runner h)
        {
            float t=a.AttackAge;
            float lead=e.Plan.Contact-t;
            float windup=1-Mathf.Clamp01(lead/e.rules.shellDiveBeats);
            float u=lead>0?windup*windup:1-Mathf.SmoothStep(0,1,-lead);
            float entrance=a.AttackStart==0?1-Mathf.SmoothStep(0,1,a.Age/1.35f):0;
            float anchor=Mathf.Lerp(e.Plan.Anchor,Road.ActorX(Road.Width+42),entrance);
            float pull=9*Mathf.SmoothStep(0,1,(e.rules.shellDiveBeats+.65f-lead)/.65f)*(1-u);
            if(lead<=0)pull=0;
            Set(a,Mathf.Lerp(anchor,X,u)+pull,Mathf.Lerp(e.Plan.Height,126,u));
            Vector2 toward=StageSpace.ScreenPoint(h.Center)-StageSpace.ScreenPoint(a.Pos);
            float face=Mathf.Atan2(-toward.y,toward.x)*Mathf.Rad2Deg;
            float phase=a.Age*360/e.Plan.Meter+360*Mathf.SmoothStep(0,1,windup);
            if(a.Age<a.OpenUntil)
            {
                a.Angle=Mathf.LerpAngle(a.TurnFrom,face+180,(e.rules.exposeBeats-a.OpenUntil+a.Age)/.16f);
                a.SpinOffset=a.Angle-phase;
            }
            else a.Angle=phase+a.SpinOffset;
            a.Open=Mathf.Abs(Mathf.DeltaAngle(face,a.Angle))>90;
            if(!a.Resolved && Slash(a,h))
            {
                a.Hit(h);h.Reward(1);
                a.TurnFrom=a.Angle;
                a.OpenUntil=a.Age+e.rules.exposeBeats;
                a.Resolved=true;
            }
            if(t>=e.Plan.Contact && !a.Resolved)
            {
                if(!h.Sliding && h.Height<26)h.Hurt();
                a.Resolved=true;
            }
            if(t>=e.Plan.Contact+1)a.Waiting=true;
        
        }

        static float Lane=>Mathf.Max(Road.HeroPixel+112,Road.Width-82);

        public static int CarLead(Balance rules)=>Mathf.CeilToInt(
            rules.carEntry+rules.carHover+(Lane-Road.HeroPixel)/(Road.Speed(rules)*rules.carSpeed));

        internal static void MoveCar(Encounter e,Actor a,Runner h)
        {
            float t=a.Age;
            var b=e.rules;
            if(a.FlightX==0)a.FlightX=Lane;
            float x,y;
            if(a.Broken)
            {
                float age=Mathf.Max(0,t-a.CrashAt);
                float fall=Mathf.Clamp01(age/b.carFall);
                x=a.CrashX-Road.Distance(e.Start+a.Start+a.CrashAt,e.Start+e.Time,b);
                y=Mathf.Lerp(a.CrashY,132,fall*fall);
            }
            else
            {
                float distance=Road.Distance(e.Start+e.Time,e.Start+a.Start+e.Plan.Contact,b)*b.carSpeed;
                float range=a.FlightX-Road.HeroPixel;
                float entry=Mathf.Clamp01(t/b.carEntry);
                x=distance>range?Mathf.SmoothStep(Road.Width+76,a.FlightX,entry):
                    Road.HeroPixel+distance;
                y=Mathf.SmoothStep(69,91,entry);
                y=Mathf.Lerp(y,120,Mathf.SmoothStep(0,1,(range-distance)/(range*.73f)));
            }
            Set(a,Road.ActorX(x),y);
            // The underside is in reach from a run or a slide. A bullet
            // still knocks the car down and turns it into a low obstacle.
            if(!a.Broken && !a.Resolved && h.Y>=a.Y && Slash(a,h))
            {
                a.Hit(h,a.Health);
                h.Reward(1);
                return;
            }
            if(!a.Resolved && Mathf.Abs(x-Road.HeroPixel)<32)
            {
                bool low=a.Broken && y>=125;
                if(low?h.Height<23:!h.Sliding && h.Height<b.carClearance)
                {
                    h.Hurt();
                    a.Resolved=true;
                }
            }
            if(x< -80)a.Gone=true;
        }
    }
}
