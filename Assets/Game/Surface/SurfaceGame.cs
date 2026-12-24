using System;
using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Neon.Surface
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(RhythmPlayer))]
    public sealed class SurfaceGame : MonoBehaviour
    {
        public SurfacePacing pacing;
        public Balance balance=new Balance();
        [Range(0,2)] public int difficulty=1;
        public InputActionAsset controls;
        RhythmPlayer music;
        WorldRhythm analysis;
        InputAction jump,slide,sword,shoot,aim;
        InputActionMap actions;
        bool jumpPressed,slidePressed;
        void QueueJump(InputAction.CallbackContext ctx){if(mode==Mode.Play)jumpPressed=true;}
        void QueueSlide(InputAction.CallbackContext ctx){if(mode==Mode.Play)slidePressed=true;}
        Conductor director;
        Runner hero;
        readonly List<Encounter> waves=new();
        SurfaceView view;
        SoundBoard sound;
        StreetMenu menu;
        enum Mode { Menu, Loading, Play, Pause, Lost }
        Mode mode;
        internal string path="",error="";
        internal int record;
        internal bool ShowMeter {get; private set;}
        internal void ToggleMeter()
        {
            ShowMeter=!ShowMeter;
            PlayerPrefs.SetInt("Surface.meter",ShowMeter?1:0);
            view.ShowMeter=ShowMeter;
        }
        internal float Volume=>music.volume;
        int next,lap,beatBase;
        float beat,elapsed,carry,drive;
        float jumpUntil=-1,shotUntil=-1,buffer=-1;
        double period;
        bool training,custom;
        int Score=>hero.Points+(int)elapsed*10;

        void Awake()
        {
            if(!pacing)pacing=Resources.Load<SurfacePacing>("SurfacePacing");
            if(!pacing)pacing=ScriptableObject.CreateInstance<SurfacePacing>();
            music=GetComponent<RhythmPlayer>();
            analysis=GetComponent<WorldRhythm>();
            music.manualStart=true;
            music.showPanel=false;
            music.repeat=true;
            path=music.filePath;
            record=PlayerPrefs.GetInt("Surface.best");
            balance.offsetMs=PlayerPrefs.GetInt("Surface.offset",balance.offsetMs);
            sound=new SoundBoard(music);
            view=new SurfaceView(transform,sound);
            view.ShowMeter=ShowMeter=PlayerPrefs.GetInt("Surface.meter",1)!=0;
            menu=new StreetMenu(this,sound);
            actions=(controls ? controls : InputSystem.actions).FindActionMap("Player",true).Clone();
            jump=actions.FindAction("Jump",true);
            slide=actions.FindAction("Slide",true);
            sword=actions.FindAction("Sword",true);
            shoot=actions.FindAction("Shoot",true);
            aim=actions.FindAction("Aim",true);
            jump.started+=QueueJump;
            slide.started+=QueueSlide;
            menu.Main();
        }

        void OnDestroy()=>view?.Dispose();
        void OnEnable()=>actions.Enable();
        void OnDisable(){actions?.Disable();Cursor.visible=true;}

        internal void Begin(bool silent,bool retry=false,bool own=false)
        {
            error="";
            training=silent;
            if(!retry)custom=own;
            if(custom && !retry)
            {
#if UNITY_EDITOR
                if(string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path.Trim('"')))
                    path=UnityEditor.EditorUtility.OpenFilePanelWithFilters("Музыка","",new[]{"Музыка","mp3,wav,ogg"});
#endif
                if(string.IsNullOrWhiteSpace(path))
                {
                    error="ВСТАВЬ ПУТЬ К ТРЕКУ";menu.Main();return;
                }
            }
            mode=Mode.Loading;
            menu.Loading();
            if(silent)music.Play(null);
            else if(retry && music.ActiveClip)music.Play(music.ActiveClip);
            else if(custom)music.LoadFile(path);
            else music.Play(sound.Theme);
        }

        void Enter()
        {
            var rules=JsonUtility.FromJson<Balance>(JsonUtility.ToJson(balance));
            rules.radius=new float[11];
            view.LoadStats(rules);
            var profile=pacing.Get(difficulty);
            rules.health=Mathf.Max(1,rules.health+profile.lifeDelta);
            rules.reloadMs+=profile.windowDeltaMs;
            rules.slashBeats=Mathf.Max(.12f,rules.slashBeats+profile.slashDelta);
            hero=new Runner(rules,rules.insurance);
            director=new Conductor(rules,music.Meter,profile,Environment.TickCount);
            elapsed=carry=beat=0;
            beatBase=lap=next=0;
            waves.Clear();
            jumpPressed=slidePressed=false;
            jumpUntil=shotUntil=buffer=-1;
            view.Reset(); menu.Hide();
            mode=Mode.Play;
            Cursor.visible=false;
        }

        internal void Menu()
        {
            music.Play(null);
            view.Reset();waves.Clear();hero=null;
            mode=Mode.Menu;
            Cursor.visible=true;
            menu.Main();
        }

        internal void Resume(bool lost)
        {
            if(lost){Begin(training,true);return;}
            music.TogglePause();
            mode=music.Paused?Mode.Pause:Mode.Play;
            Cursor.visible=music.Paused;
            jumpPressed=slidePressed=false;
            if(music.Paused)menu.Summary(false,Score,hero,record);
            else {menu.Hide();jumpUntil=shotUntil=buffer=-1;}
        }

        void LateUpdate()
        {
            bool title=mode==Mode.Menu || mode==Mode.Loading;
            var mood=music.Events.Mood;
            view.Frame(title?Time.unscaledTime*.5f:elapsed,hero,waves,mood,title,!title&&mode!=Mode.Play,(float)music.Tempo);
        }

        void Update()
        {
            var kb=Keyboard.current;
            if(mode==Mode.Loading)
            {
                if(music.Busy)
                {
                    if(analysis)menu.message.text=$"АНАЛИЗ ТРЕКА    {analysis.Progress:P0}";
                    return;
                }
                if(!training && !music.ActiveClip)
                {
                    error="НЕ УДАЛОСЬ ОТКРЫТЬ ТРЕК";mode=Mode.Menu;menu.Main();return;
                }
                Enter();return;
            }
            if(mode==Mode.Menu)return;
            if(mode==Mode.Lost)
            {
                if(kb!=null && kb.rKey.wasPressedThisFrame)Resume(true);
                return;
            }
            if(kb!=null && kb.escapeKey.wasPressedThisFrame){Resume(false);return;}
            if(mode!=Mode.Play)return;
            if(kb!=null && kb.mKey.wasPressedThisFrame)ToggleMeter();
            period=60/music.Tempo;
            var pulse=music.Events.Current;
            if(lap!=music.Lap)
            {
                beatBase+=next;carry=elapsed;lap=music.Lap;next=0;
            }
            if(kb!=null)
            {
                jumpPressed|=kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
                slidePressed|=kb.leftCtrlKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            }
            if(pulse.Bar==0)return;
            beat=(pulse.Bar-1)*music.Meter+pulse.Beat-1+
                (pulse.Step-1f)/music.Subdivision+(float)((music.Position-pulse.Seconds)/period);
            float now=Mathf.Max(elapsed,carry+beat);
            for(int i=waves.Count-1;i>=0;i--)
            {
                var e=waves[i];
                if(e.Actors.TrueForAll(a=>a.Gone))
                    waves.RemoveAt(i);
            }
            while(beat>=next)Schedule(next++);
            hero.Held=jump.IsPressed() || kb!=null && (kb.spaceKey.isPressed || kb.wKey.isPressed);
            hero.SlideHeld=slide.IsPressed() || kb!=null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.sKey.isPressed);
            while(elapsed+.025f<now)
            {
                elapsed+=.025f;
                hero.Advance(elapsed);
                TryJump(elapsed);
                foreach(var e in waves)e.Tick(elapsed,hero);
            }
            elapsed=now;hero.Advance(now);
            float grace=(float)(.085/period);
            bool down=slidePressed || slide.WasPressedThisFrame();
            bool up=jumpPressed || jump.WasPressedThisFrame();
            bool cut=sword.WasPressedThisFrame(),pressed=shoot.WasPressedThisFrame();
            if(hero.Rhythm.Tick(beatBase+beat,period,music.Meter,hero.Rules,down||up||cut||pressed))
                sound.Play("Charge",180,1);
            if(down)
            {
                hero.Motion.Down(hero.Rules);
                jumpUntil=-1;
            }
            if(up)jumpUntil=now+hero.Rules.jumpBufferMs*.001f/(float)period;
            jumpPressed=slidePressed=false;
            TryJump(now);
            hero.Aim=view.Aim(aim.ReadValue<Vector2>());
            if(cut)buffer=now+grace;
            if(buffer>=now && !hero.Cutting){hero.Slash();buffer=-1;}

            if(pressed)shotUntil=now+grace;
            if(pressed&&hero.Ammo==0 || shotUntil>=now && hero.Ammo>0 && hero.Ready<=now)
            {
                shotUntil=-1;
                float trace=hero.Trace;
                hero.Shoot((beat-Math.Round(beat))*period*1000);
                if(hero.Trace>trace)
                {
                    float reach=650;
                    Actor selected=null;
                    foreach(var e in waves)selected=e.FindHit(hero,ref reach)??selected;
                    Encounter.Strike(hero,selected);
                }
            }
            foreach(var e in waves)e.Tick(now,hero);
            if(hero.Life>0)return;
            music.TogglePause();mode=Mode.Lost;Cursor.visible=true;
            if(Score>record)
            {
                record=Score;PlayerPrefs.SetInt("Surface.best",record);PlayerPrefs.Save();
            }
            menu.Summary(true,Score,hero,record);
        }

        void TryJump(float now)
        {
            if(hero.Jumping || jumpUntil<now || waves.Exists(e=>e.LowCeiling))return;
            hero.Motion.Jump(hero.Rules);
            jumpUntil=-1;
        }

        void Schedule(int step)
        {
            var map=music.Events.Map;
            double seconds=music.First+step*period;
            double limit=music.Duration;
            int phrase=0,offset=0,cycle=0;
            if(map!=null)
            {
                map.Locate(seconds+.0001,out var here,out var following);
                if(here.Id>0)
                {
                    phrase=here.Id;
                    offset=step-(int)Math.Round((here.Start-music.First)/period);
                    limit=here.End;
                    cycle=Mathf.Max(1,Mathf.RoundToInt((float)((here.End-here.Start)/period)));
                }
                else if(following.Id>0)
                {
                    limit=following.Start;
                    cycle=Mathf.RoundToInt((float)((limit-music.First)/period));
                }
                var mood=map.Evaluate(Math.Min(seconds+2*period,limit));
                double forecast=Math.Min(limit,seconds+music.Meter*period);
                var bar=map.DynamicsAt(forecast,MusicWindow.Bar);
                var context=map.DynamicsAt(forecast,MusicWindow.FourBars);
                float sustained=bar.DriveIntegral/(float)Math.Max(.001,bar.Elapsed);
                float baseline=context.DriveIntegral/(float)Math.Max(.001,context.Elapsed);
                drive=Mathf.Clamp01(.4f*sustained+.25f*mood.Drive+.2f*mood.Tension+
                    .15f*mood.Attack+.65f*(sustained-baseline)+.1f*bar.Velocity.Drive);
            }
            else drive=training? .47f+.36f*Mathf.Sin(elapsed*.13f):(float)music.Intensity;

            if(training){phrase=1;offset=step%(music.Meter*8);}
            if(phrase==0)
            {
                phrase=-1;offset=step;
                if(cycle==0 && !double.IsInfinity(limit) && limit>music.First)
                    cycle=Mathf.CeilToInt((float)((limit-music.First)/period));
            }
            int clock=Mathf.RoundToInt(carry)+step;
            var plan=director.Next(clock,phrase,offset,drive,(float)music.Tempo,map,seconds,
                (float)music.Confidence,waves,training?music.Meter*8:cycle);
            if(plan.Length==0)return;
            foreach(var wave in waves)
                if(wave.Plan.Main==plan.Main && wave.Resume(carry+step,plan))return;
            waves.Add(new Encounter(plan,carry+step,hero.Rules){Neighbours=waves});
        }
    }
}