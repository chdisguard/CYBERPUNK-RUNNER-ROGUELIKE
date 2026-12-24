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
        [Min(.3f)] public float comboWindow = 1.15f;
        [Range(60,230)] public int jumpBufferMs=155;
        [Min(80)] public float roadPixelsPerBeat=148;
        [Range(1,3)] public float ninjaApproach=2.65f;
        [Range(1,2.7f)] public float copApproach=2.25f;
        [Range(1,12)] public int perfectBars=5;
        [Range(35,150)] public int perfectWindowMs=90;
        [Min(1)] public int perfectMultiplier=3;
        [Min(32)] public float apexPixels=57;
        [Min(.7f)] public float apexBeats=1.48f;
        [Min(1)] public float releaseGravity=1.75f;
        [Min(60)] public float diveSpeed=205;
        [Min(.1f)] public float exposeBeats=1.6f;
        public Vector2 dartRange=new(124,175), gunnerRange=new(178,224), shellRange=new(142,213);
        public Vector2 flightHeight=new(42,72);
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
        Bolt, Barrier, Roof, Rail, Gap, Pit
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
            if(Cutting)return;
            Combo=Now>comboEnd?1:Combo%3+1;
            Swing++;
            SlashEnd=Now+Rules.slashBeats;
            comboEnd=Now+Rules.comboWindow;
        }

        public void Shoot(double timingErrorMs)
        {
            if (Ammo == 0)
            {
                if (Math.Abs(timingErrorMs-Rules.offsetMs) <= Rules.reloadMs) {Ammo++;ReloadEnd=Now+.18f;}
                else Miss = Now + .35f;
                return;
            }
            if (Now < Ready) return;
            Ammo--;
            Ready = Now + Rules.shotBeats;
            Vector2 pivot=SurfaceView.ScreenPoint(Center);
            Impact = pivot+(Aim-pivot).normalized*650;
            Trace = Now + .16f;

        }
    }

    public sealed class Actor
    {
        public readonly Kind Type;
        public readonly float Start;
        public readonly int Slot;
        public int Health, LastSwing, Blocks, Shots;
        public bool Sound;
        public bool Gone, Active, Resolved, Broken, Falling, Reflected;
        public float X,Y, Age, OpenUntil, HitUntil, FallY, Next, LockY = 134;
        public Vector2 Origin, Target;
        public Actor Owner;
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
            HitUntil = hero.Now + .16f;
            Health -= damage*hero.Power;
            if (Health > 0) return;
            Gone = true;
            hero.Points += 100;
            hero.Kills++;
        }
    }
}