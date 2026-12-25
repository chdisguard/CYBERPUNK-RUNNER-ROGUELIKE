using UnityEngine;
using static Neon.Surface.Kind;
using static Neon.Surface.Runner;
using static Neon.Surface.Encounter;

namespace Neon.Surface
{
    internal static class Hazards
    {
        internal static void Terrain(Encounter e,Actor a,Runner h)
        {
            var t=a.Age;
            if(a.Type==PulseLaser)
            {
                float elapsed=t-e.Plan.Contact;
                Set(a,X,Floor-e.rules.pulseElevation);
                if(elapsed>=e.rules.pulseDuration){a.Gone=true;return;}
                if(elapsed>=0 && !a.Resolved && Mathf.Abs(h.Y-a.Y)<=(h.Sliding?6:14)+2)
                {
                    h.Hurt();
                    a.Resolved=true;
                }
                return;
            }
            float roadX=Road.Position(e.Start+e.Time,e.Start+a.Start+e.Plan.Contact,e.rules);
            Set(a,Road.ActorX(roadX),Floor);
            if (a.Type==Gap || a.Type==Pit)
            {
                if (e.LocalHole(X) && h.Height<5 && !a.Resolved)
                { h.Hurt(); a.Resolved=true; }
            }
            else if (Mathf.Abs(roadX-Road.HeroPixel)<13 &&
                ((a.Type!=Roof && h.Height<23) ||
                (a.Type==Roof && !h.Sliding))) h.Hurt();
            a.Gone=roadX+(a.Type==Pit || a.Type==Gap?Road.HoleEnd(a.Type):16)<-8;
        }

        internal static void Projectile(Encounter e,Actor a,Runner h)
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
            float remaining=a.Next-e.Time;
            float fraction=Mathf.Clamp01(1-remaining/e.rules.boltFlightBeats);
            float pixel=Mathf.Lerp(Road.Pixel(a.Origin.x),Road.HeroPixel,fraction);
            float y=Mathf.Lerp(StageSpace.ScreenPoint(a.Origin).y,StageSpace.ScreenPoint(a.Target).y,fraction);
            float worldY=y-216+Floor;
            Set(a,Road.ActorX(pixel),worldY<100?100+(worldY-100)/1.65f:worldY);
            if(remaining>0)return;
            if (Slash(a,h))
            {
                h.Reward(1);
                a.Reflected=true;
                a.Origin=a.Pos;
                a.Target=a.Owner.Pos;
                a.Next=t;
            }
            else
            {
                if (!h.Sliding && h.Height<28) h.Hurt();
                a.Gone=true;
            }
        
        }

    }
}
