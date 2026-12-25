using System.Collections.Generic;
using UnityEngine;

namespace Neon.Surface
{
    // Reject overlapping commitments before picking a cast. Run the same Motion
    // transitions used in play, including the minimum slide and jump release.
    internal static class Playable
    {
        public static bool Fits(List<ActionLine> existing,ActionLine candidate,Balance rules,int simultaneous)
        {
            var sequence=new List<Decision>(candidate.Steps);
            var active=new List<ActionLine>{candidate};
            foreach(var other in existing)
            {
                if(other.Start<=candidate.End && candidate.Start<=other.End)active.Add(other);
                if(other.End+4<candidate.Steps[0].At || other.Steps[0].At>candidate.End+4)continue;
                if(other.Contact<=candidate.End+.55f && candidate.Contact<=other.End+.55f)return false;
                sequence.AddRange(other.Steps);
            }
            foreach(var window in active)
            {
                int count=0;
                foreach(var line in active)
                    if(line.Start<=window.Start && line.End>=window.Start)count++;
                if(count>simultaneous)return false;
            }
            sequence.Sort((a,b)=>a.At.CompareTo(b.At));
            var motion=new Motion();
            float time=sequence[0].At,hold=-1,sword=-1,gun=-1;
            int ammo=0;
            foreach(var step in sequence)
            {
                while(time+.0001f<step.At)
                {
                    float dt=Mathf.Min(.025f,step.At-time);
                    motion.Step(dt,time<hold,time<hold,rules);
                    time+=dt;
                }
                switch(step.Input)
                {
                    case InputBeat.Jump:
                        if(motion.Air || time<hold-.01f)return false;
                        motion.Jump(rules);hold=step.Until;
                        break;
                    case InputBeat.Slide:
                        if(motion.Air || time<hold-.01f)return false;
                        motion.Down(rules);hold=step.Until;
                        break;
                    case InputBeat.Sword:
                        if(time+.001f<sword || motion.Height>28 && time>hold+.05f)return false;
                        sword=time+Mathf.Max(rules.swordInterval,rules.slashBeats);
                        // No ammo credit is required from destructible targets.
                        break;
                    case InputBeat.Reload:
                        if(step.At%1!=0 || time+.001f<gun)return false;
                        if(ammo==0)ammo++;
                        break;
                    case InputBeat.Shot:
                        if(ammo==0 || time+.001f<gun || rules.shotBeats>1)return false;
                        ammo--;gun=time+rules.shotBeats;
                        break;
                }
            }
            return true;
        }
    }
}
