using System.Collections.Generic;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    public readonly struct Pattern
    {
        public readonly Kind Main;
        public readonly int Meter,Count,Length,Contact;
        public readonly float Anchor,Height;
        public readonly int Shots;
        public readonly bool Bonus;
        readonly float[] offsets;
        readonly float phase;
        // Start on a whole pulse, including when a later contact is syncopated.
        internal float DiveBeats(int slot)=>Main==Dart?1+DartContact(slot)%1:1;
        // Actor slots stay dense. Formation positions include an empty beat.
        internal static bool SkipsBeat(float interval)=>System.Math.Abs(interval-2f)<.001f;
        internal static int FormationSlot(float[] times,int actor)
        {
            int position=actor;
            if(times!=null)
                for(int i=1;i<=actor;i++)
                    if(SkipsBeat(times[i]-times[i-1]))position++;
            return position;
        }
        internal int DartPosition(int actor)=>FormationSlot(offsets,actor);
        internal int FormationSize=>DartPosition(Count-1)+1;
        public float DartContact(int slot)=>Contact+phase+(offsets==null?slot:offsets[slot]);
        // Shared conveyor position. A missing slot travels with the queue.
        internal float QueuePosition(float age)
        {
            float launch=DartContact(0)-DiveBeats(0);
            float head=FormationSize;
            if(age<launch)return head+age-launch;
            for(int i=1;i<Count;i++)
            {
                float next=DartContact(i)-DiveBeats(i);
                float target=FormationSize+DartPosition(i);
                if(age<next)return head+(target-head)*(age-launch)/(next-launch);
                head=target;
                launch=next;
            }
            return head;
        }
        public int FinalDive=>Length-1;
        public float BeamEnd=>Contact+(Main==Laser?.45f:1.16f);
        public float Windup(float age,int shot,Balance rules)=>Arrival(shot)-rules.boltFlightBeats-age;
        public int Grab(int index)=>Contact*(index+1);

        public IEnumerable<float> Contacts()
        {
            if(Bonus)yield break;
            if(Main!=Turret && Main!=Gunner)yield return Main==Dart?DartContact(0):Contact;
            for(int i=0;i<Shots;i++)yield return Arrival(i);
            switch(Main)
            {
                case Dart:for(int i=1;i<Count;i++)yield return DartContact(i);break;
                case Truck:case Pit:yield return Contact+1;break;
                case Cop:yield return Grab(1);yield return Grab(2);break;
                case Gunner:yield return FinalDive;break;
            }
        }
        // Ordinals refer to arrival at the runner, never the muzzle flash.
        public float Arrival(int shot)=>Main==Turret && offsets!=null?DartContact(shot):Contact+shot+(Main==Gunner?shot/2:Main==Bike?3+shot/3:0);

        public Pattern(Kind kind,int meter,Balance b,float x,float y,int contact,int count,bool bonus=false,float[] offsets=null,float phase=0)
        {
            this.phase=kind==Dart?phase:0;this.offsets=offsets;Bonus=bonus;Main=kind;Meter=meter;Count=count;Anchor=x;Height=y;Contact=contact;
            Shots=kind switch {Gunner=>b.bursts*2,Bike=>6,Turret=>2,_=>0};
            Length=kind switch
            {
                Dart when bonus=>b.bonusOrbitBeats+3,
                Dart=>contact+(offsets==null?count:UnityEngine.Mathf.CeilToInt(phase+offsets[count-1]))+1,Gunner=>contact+b.bursts*3+1,
                Shell=>contact+2,Laser or PulseLaser=>contact+2,Car=>contact+4,Bot=>contact+2*meter+3,
                Ninja=>7,Bike=>14,Truck=>contact+3,Turret=>contact+5,Cop=>11,_=>5
            };
        }
    }

}
