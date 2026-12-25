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
        RunnerInput input;
        Conductor director;
        SurfaceScore score;
        RegionRoute route;
        internal bool Regions=>PlayerPrefs.GetInt("NeoRunner.Regions",1)!=0;
        internal void ToggleRegions()=>PlayerPrefs.SetInt("NeoRunner.Regions",Regions?0:1);
        Runner hero;
        readonly List<Encounter> waves=new();
        UnitCatalog catalog;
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
        int lap,beatBase;
        float beat,elapsed,carry;
        double period;
        bool training,custom;
        int Score=>hero.Points+(int)elapsed*10;

        void Awake()
        {
            if(!pacing)pacing=Resources.Load<SurfacePacing>("SurfacePacing");
            if(!pacing)pacing=ScriptableObject.CreateInstance<SurfacePacing>();
            music=GetComponent<RhythmPlayer>();
            music.manualStart=true;
            music.showPanel=false;
            music.repeat=true;
            path=music.filePath;
            record=PlayerPrefs.GetInt("Surface.best");
            balance.offsetMs=PlayerPrefs.GetInt("Surface.offset",balance.offsetMs);
            sound=new SoundBoard(music);
            catalog=new UnitCatalog();
            view=new SurfaceView(transform,sound,catalog);
            view.ShowMeter=ShowMeter=PlayerPrefs.GetInt("Surface.meter",1)!=0;
            menu=new StreetMenu(this,sound);
            input=new RunnerInput(controls ? controls : InputSystem.actions);
            menu.Main();
        }

        void OnDestroy(){input?.Dispose();view?.Dispose();}
        void OnEnable()
        {
            input.Enable();
            music.GetComponent<RhythmEvents>().EnergyChangePreview+=OnEnergyChange;
        }
        void OnEnergyChange(double seconds,bool increase)
        {
            if(mode!=Mode.Play || director==null)return;
            var map=music.Events.Map;
            float at=(float)(map?.Beat(seconds)??(music.BeatPosition+(seconds-music.Position)*music.Tempo/60));
            director.Preview(at,increase);
        }
        void OnDisable()
        {
            if(music && music.Events)music.Events.EnergyChangePreview-=OnEnergyChange;
            input?.Disable();Cursor.visible=true;
        }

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
                    error="Укажите путь к треку";menu.Main();return;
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
            catalog.LoadStats(rules);
            var profile=pacing.Get(difficulty);
            rules.health=Mathf.Max(1,rules.health+profile.lifeDelta);
            rules.reloadMs+=profile.windowDeltaMs;
            rules.slashBeats=Mathf.Max(.12f,rules.slashBeats+profile.slashDelta);
            if(music.Events.Map!=null && rules.tempoLeadSeconds>.001f)
                rules.motion=new RoadMotion(music.Events.Map,rules.tempoLeadSeconds);
            hero=new Runner(rules,rules.insurance);
            director=new Conductor(rules,music.Meter,profile,Environment.TickCount,pacing.direction);
            view.Route=route=Regions?new RegionRoute(pacing.regions,music.Meter):null;
            score=new SurfaceScore(music,pacing.direction,training);
            elapsed=carry=beat=0;
            beatBase=lap=0;
            waves.Clear();
            input.Reset();
            view.Reset(); menu.Hide();
            mode=Mode.Play;
            Cursor.visible=false;
        }

        internal void Menu()
        {
            music.Play(null);
            view.Route=route=null;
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
            input.Reset();
            if(music.Paused)menu.Summary(false,Score,hero,record);
            else menu.Hide();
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
                    menu.message.text=$"Анализ трека  {music.Progress:P0}";
                    return;
                }
                if(!training && !music.ActiveClip)
                {
                    error="Не удалось открыть трек";mode=Mode.Menu;menu.Main();return;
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
                beatBase+=Mathf.CeilToInt(beat);carry=elapsed;hero.Rules.motion?.Loop(carry);lap=music.Lap;director.Loop();
            }
            if(pulse.Bar==0)return;
            beat=(float)music.BeatPosition;
            float now=Mathf.Max(elapsed,carry+beat);
            for(int i=waves.Count-1;i>=0;i--)
            {
                var e=waves[i];
                if(e.Actors.TrueForAll(a=>a.Gone))
                    waves.RemoveAt(i);
            }
            input.Read(hero,view);
            if(route!=null)
            {
                bool choosing=route.Choosing;
                route.Advance(now,input.JumpEdge,input.SlideEdge);
                if(route.Choosing || route.Crossing || choosing)
                {
                    input.ConsumeRoute(hero);
                    // Persistent pursuers peel off as the junction approaches.
                    if(route.Choosing)
                    {
                        foreach(var wave in waves)
                            foreach(var actor in wave.Actors)
                                if(actor.Type==Kind.Cop || actor.Type==Kind.Shell)
                                    actor.Retiring=true;
                    }
                    if(route.Crossing)waves.Clear();
                }
            }
            director.Prepare(beat,score,(float)music.Intensity,(float)music.Tempo,route,carry);
            if(route==null || !route.Choosing && !route.Crossing)
                while(director.Take(beat,waves,out float start,out var plan))Spawn(carry+start,plan);
            while(elapsed+.025f<now)
            {
                elapsed+=.025f;
                hero.Advance(elapsed);
                input.TryJump(hero,waves);
                foreach(var e in waves)e.Tick(elapsed,hero,true);
            }
            elapsed=now;hero.Advance(now);
            if(input.Apply(hero,waves,beatBase+beat,period,music.Meter,music.TimingErrorMs,director,beat))
                sound.Play("Charge",180,1);
            foreach(var e in waves)e.Tick(now,hero);
            if(hero.Life>0)return;
            music.TogglePause();mode=Mode.Lost;Cursor.visible=true;
            if(Score>record)
            {
                record=Score;PlayerPrefs.SetInt("Surface.best",record);PlayerPrefs.Save();
            }
            menu.Summary(true,Score,hero,record);
        }

        void Spawn(float start,Pattern plan)
        {
            foreach(var wave in waves)
                if(wave.Plan.Main==plan.Main && wave.Resume(start,plan))return;
            waves.Add(new Encounter(plan,start,hero.Rules){Neighbours=waves});
        }
    }
}
