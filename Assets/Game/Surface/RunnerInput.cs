using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Neon.Surface
{
    // One source of bindings. Queue only edges; holding never repeats an action.
    internal sealed class RunnerInput : IDisposable
    {
        readonly InputActionMap actions;
        readonly InputAction jump,slide,sword,shoot,aim;
        float jumpUntil,shotUntil,slashUntil;
        bool up,down,cut,fire;

        public RunnerInput(InputActionAsset controls)
        {
            actions=controls.FindActionMap("Player",true).Clone();
            jump=actions.FindAction("Jump",true);
            slide=actions.FindAction("Slide",true);
            sword=actions.FindAction("Sword",true);
            shoot=actions.FindAction("Shoot",true);
            aim=actions.FindAction("Aim",true);
            actions.actionTriggered+=Capture;
            Reset();
        }

        void Capture(InputAction.CallbackContext ctx)
        {
            if(!ctx.started)return;
            if(ctx.action==jump)up=true;
            if(ctx.action==slide)down=true;
            if(ctx.action==sword)cut=true;
            if(ctx.action==shoot)fire=true;
        }

        public bool JumpEdge=>up;
        public bool SlideEdge=>down;
        public void Enable()=>actions.Enable();
        public void Disable(){actions.Disable();Reset();}
        public void Dispose()
        {
            actions.actionTriggered-=Capture;
            actions.Dispose();
        }

        public void Reset()
        {
            up=down=cut=fire=false;
            jumpUntil=shotUntil=slashUntil=-1;
        }

        public void ConsumeRoute(Runner hero)
        {
            up=down=false;
            jumpUntil=-1;
            hero.Held=hero.SlideHeld=false;
        }

        public void Read(Runner hero,SurfaceView view)
        {
            hero.Held=jump.IsPressed();
            hero.SlideHeld=slide.IsPressed();
            hero.Aim=view.Aim(aim.ReadValue<Vector2>());
        }

        public void TryJump(Runner hero,List<Encounter> waves)
        {
            if(hero.Jumping || jumpUntil<hero.Now || waves.Exists(e=>e.LowCeiling))return;
            hero.Motion.Jump(hero.Rules);
            jumpUntil=-1;
        }

        public bool Apply(Runner hero,List<Encounter> waves,float beat,double period,int meter,double errorMs,Conductor director,float localBeat)
        {
            float now=hero.Now;
            float grace=hero.Rules.weaponBufferMs*.001f/(float)period;
            float ms=Mathf.Max(1,(float)period*1000);
            bool onCue=director.OnCue(localBeat-hero.Rules.offsetMs/ms,
                Mathf.Min(.45f,hero.Rules.perfectWindowMs/ms),up,down,cut,fire);
            bool perfect=hero.Rhythm.Tick(beat,period,meter,hero.Rules,down||up||cut||fire,onCue);
            if(down){hero.Motion.Down(hero.Rules);jumpUntil=-1;}
            if(up)jumpUntil=now+hero.Rules.jumpBufferMs*.001f/(float)period;
            TryJump(hero,waves);
            if(cut)slashUntil=now+grace;
            if(slashUntil>=now && hero.CanSlash){hero.Slash();slashUntil=-1;}
            if(fire)shotUntil=now+grace;
            if((fire && hero.Ammo==0) || (shotUntil>=now && hero.Ammo>0 && hero.Ready<=now))
            {
                shotUntil=-1;
                if(hero.Shoot(errorMs))Encounter.ResolveShot(hero,waves);
            }
            up=down=cut=fire=false;
            return perfect;
        }
    }
}
