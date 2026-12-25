using System;
using UnityEngine;

namespace Neon.Surface
{
    [Serializable]
    public sealed class Balance
    {
        [Range(1,9)] public int health = 5;
        [Range(0,3)] public int insurance = 2;
        [Range(.25f,1.5f)] public float shotBeats = 1;
        [Range(40,200)] public int reloadMs = 120;
        [Range(-150,150)] public int offsetMs;
        [Range(.15f,.5f)] public float slashBeats = .24f;
        [Range(.5f,1.5f)] public float swordInterval=.85f;
        [Min(.3f)] public float comboWindow = 1.15f;
        [Range(0,180)] public int weaponBufferMs=85;
        [Range(60,230)] public int jumpBufferMs=155;
        [Range(0,2)] public float tempoLeadSeconds=.85f;
        [NonSerialized] internal RoadMotion motion;
        [Min(80)] public float roadPixelsPerBeat=148;
        [Range(1,3)] public float ninjaApproach=2.65f;
        [Range(1,2.7f)] public float copApproach=2.25f;
        [Range(.5f,2)] public float carEntry=1;
        [Range(.5f,3)] public float carHover=1.35f;
        [Range(1.15f,3)] public float carSpeed=1.65f;
        [Range(.18f,.8f)] public float carFall=.42f;
        [Range(30,50)] public float carClearance=40;
        [Range(.5f,3)] public float pulseCharge=2;
        [Range(.12f,.75f)] public float pulseDuration=.42f;
        [Range(16,24)] public float pulseElevation=19;
        [Range(48,78)] public float copRear=65;
        [Range(65,150)] public float copFront=106;
        [Range(8,40)] public float copPatrolPixels=27;
        [Range(1,6)] public float copPatrolBeats=3;
        [Range(.65f,1.3f)] public float copWindup=1;
        [Range(1,4)] public int copSwordDamage=3;
        [Range(.04f,.16f)] public float flashSeconds=.085f;
        [Range(1,12)] public int perfectBars=5;
        [Range(35,150)] public int perfectWindowMs=90;
        [Min(1)] public int perfectMultiplier=3;
        [Min(32)] public float apexPixels=57;
        [Min(.7f)] public float apexBeats=1.48f;
        [Min(1)] public float releaseGravity=1.75f;
        [Min(60)] public float diveSpeed=205;
        [Range(3,6)] public int shellLeadBeats=4;
        [Range(1.1f,2)] public float shellDiveBeats=1.45f;
        [Range(.35f,1.25f)] public float boltFlightBeats=.78f;
        [Range(1,3)] public int botSwordDamage=2;
        [Min(.1f)] public float exposeBeats=1.6f;
        public Vector2 dartRange=new(124,175), gunnerRange=new(178,224), shellRange=new(142,213);
        public Vector2 flightHeight=new(42,72);
        [Range(.35f,1)] public float dartStepBeats=.68f;
        [Range(20,54)] public float dartSpacing=38;
        [Range(.05f,.24f)] public float dartGrace=.14f;
        [Range(3,12)] public int bonusOrbitBeats=6;
        [Range(2,5)] public int swarm = 3;
        [Range(0,1)] public float pressure = .55f;
        [Range(1,3)] public int bursts = 3;
        [Range(1,4)] public int magazineBonus = 3;
        [NonSerialized] public float[] radius=new float[11];
        public int[] hp = {1,2,3,3,1,3,1,2,2,1,9};
    }

    public enum Kind
    {
        Dart, Gunner, Shell, Laser, Car, Bot, Ninja, Bike, Truck, Turret, Cop,
        Bolt, Barrier, Roof, PulseLaser, Gap, Pit
    }

    public sealed class Runner
    {
        public const float X = 66, Floor = 148;
        public readonly Balance Rules;
        public int Life, Ammo, Points, Chain, Swing, Damage, Kills;
        public bool Held, SlideHeld;
        public float ReloadEnd, Now, SafeUntil, SlashEnd, Ready, Flash, Trace, Miss;
        public Vector2 Aim, Impact;
        public readonly Motion Motion=new();
        public readonly PerfectRun Rhythm=new();
        public int Power=>Rhythm.Active?Rules.perfectMultiplier:1;
        public bool Sliding => Motion.Sliding;
        public bool Jumping => Motion.Air;
        public float SwordReady {get;private set;}
        public bool CanSlash=>Now>=SwordReady;
        public bool Cutting => Swing>0 && Now < SlashEnd;
        public int Combo {get; private set;}
        float comboEnd;
        public float Height => Motion.Height;
        public float Y => Floor - Height - (Sliding ? 6 : 14);
        public Vector2 Center => new Vector2(X,Y);

        public Runner(Balance rules, int rounds)
        {
            Rules = rules;
            Ammo = rounds;
            Life = rules.health;
        }

        public void Advance(float time)
        {
            Motion.Step(Mathf.Max(0,time-Now),Held,SlideHeld,Rules);
            Now=time;
        }

        public void Hurt()
        {
            if (Now < SafeUntil) return;
            Life--;
            Damage++;
            Chain = 0;
            SafeUntil = Now + 1;
            Flash = Now + .22f;
        }

        public void Reward(int rounds)
        {
            Ammo = Mathf.Min(3,Ammo+rounds);
            Points += 50 + Mathf.Min(Chain++,20)*5;
        }

        public void Slash()
        {
            if(!CanSlash)return;
            Combo=Now>comboEnd?1:Combo%3+1;
            Swing++;
            SlashEnd=Now+Rules.slashBeats;
            SwordReady=Now+Mathf.Max(Rules.swordInterval,Rules.slashBeats);
            comboEnd=Mathf.Max(SwordReady+.1f,Now+Rules.comboWindow);
        }

        public bool Shoot(double timingErrorMs)
        {
            if (Ammo == 0)
            {
                if (Math.Abs(timingErrorMs-Rules.offsetMs) <= Rules.reloadMs) {Ammo++;ReloadEnd=Now+.18f;}
                else Miss = Now + .35f;
                return false;
            }
            if (Now < Ready) return false;
            Ammo--;
            Ready = Now + Rules.shotBeats;
            Vector2 pivot=StageSpace.ScreenPoint(Center);
            Impact = pivot+(Aim-pivot).normalized*650;
            Trace = Now + .16f;
            return true;

        }
    }

    public sealed class Actor
    {
        internal Encounter.Behavior Behavior;
        public readonly Kind Type;
        public readonly float Start;
        public readonly int Slot;
        public int Health, LastSwing, Blocks, Shots;
        public bool Retiring;
        public bool Gone, Active, Resolved, Broken, Falling, Reflected;
        public float X,Y, Age, OpenUntil, HitUntil, FallY, Next, LockY = 134;
        public Vector2 Origin, Target;
        public Actor Owner;
        public bool Disarmed;
        public float CrashAt,CrashX,CrashY,FlightX;
        internal enum CopState { Enter, Guard, Dash, Recover, Patrol, Stunned, Fall }
        internal CopState Phase;
        internal float PatrolStart,ResumeX;
        public int Passes;
        public bool FromFront;
        public int Impacts;
        public void Impact(Runner hero)
        {
            HitUntil=hero.Now+.16f;
            Impacts++;
        }
        public bool Open, Waiting, Leaping;
        public float Angle, TurnFrom, LeapStart, AttackStart, SpinOffset;
        public float AttackAge=>Age-AttackStart;
        public Vector2 Pos => new Vector2(X,Y);
        public bool Terrain => Type >= Kind.Barrier;
        public Actor(Kind kind, float start, Balance rules, int slot = 0)
        {
            Type = kind;
            Start = start;
            Slot = slot;
            Health = (int)kind < rules.hp.Length ? rules.hp[(int)kind] : 1;
        }
        public void Hit(Runner hero, int damage = 1)
        {
            Impact(hero);
            Health -= damage*hero.Power;
            if (Health > 0) return;
            Gone = true;
            hero.Points += 100;
            hero.Kills++;
        }
    }
}