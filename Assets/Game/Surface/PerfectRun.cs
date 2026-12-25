using UnityEngine;

namespace Neon.Surface
{
    // One credit per beat, even when both weapons and movement are used together.
    public sealed class PerfectRun
    {
        public bool Active {get; private set;}
        public int Count {get; private set;}
        public float Phase {get; private set;}
        public float Progress {get; private set;}
        int last=int.MinValue;

        public void Break()
        {
            Active=false;
            Progress=0;
            Count=0;
            last=int.MinValue;
        }

        public bool Tick(float beat,double period,int meter,Balance b,bool pressed,bool onCue=false)
        {
            float ms=(float)period*1000;
            if(ms<=0)return false;
            float time=beat-b.offsetMs/ms;
            Phase=Mathf.Repeat(time,1);
            float window=Mathf.Min(.45f,b.perfectWindowMs/ms);
            if(Count>0 && time>last+1+window)Break();
            if(!pressed)return false;
            int nearest=Mathf.RoundToInt(time);
            if(Mathf.Abs(time-nearest)>window){if(!onCue)Break();return false;}
            if(nearest==last)return false;
            if(Count>0 && nearest!=last+1)Break();
            last=nearest;
            int target=Mathf.Max(1,meter*b.perfectBars);
            Count=Mathf.Min(target,Count+1);
            Progress=(float)Count/target;
            if(Active || Count<target)return false;
            Active=true;
            return true;
        }
    }
}
