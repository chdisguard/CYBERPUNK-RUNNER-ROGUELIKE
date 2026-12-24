using UnityEngine;

namespace Neon.Surface
{
    public sealed class Motion
    {
        public enum Phase { Run, Rise, Fall, Dive, Slide }
        public Phase State { get; private set; }
        public bool Sliding=>State==Phase.Slide;
        public bool Air=>!Sliding && State!=Phase.Run;
        public float Height {get; private set;}
        float speed, slideTime;
        bool released;

        public void Jump(Balance b)
        {
            if(Air)return;
            State=Phase.Rise;
            speed=2*b.apexPixels/b.apexBeats;
            released=false;
        }

        public void Down(Balance b)
        {
            if(Air){State=Phase.Dive;speed=-b.diveSpeed;}
            else {State=Phase.Slide;slideTime=0;}
        }

        public void Step(float dt,bool up,bool down,Balance b)
        {
            if(dt<=0)return;
            if(Sliding)
            {
                slideTime+=dt;
                if(slideTime>=3 || slideTime>=1&&!down)State=Phase.Run;
                return;
            }
            if(!Air)return;
            released|=!up;
            float gravity=2*b.apexPixels/(b.apexBeats*b.apexBeats);
            if(released)gravity*=b.releaseGravity;
            if(speed<0)gravity*=1.08f;
            Height+=dt*(speed-.5f*gravity*dt);
            speed-=dt*gravity;
            if(speed<=0 && State==Phase.Rise)State=Phase.Fall;
            if(Height>0)return;
            bool dive=State==Phase.Dive;
            Height=0;
            State=Phase.Run;
            if(dive)Down(b);
        }
    }
}
