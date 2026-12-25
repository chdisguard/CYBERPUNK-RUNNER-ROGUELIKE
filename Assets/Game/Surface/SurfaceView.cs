using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Neon.Surface.Runner;
using static Neon.Surface.StageSpace;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    // One world unit = 32 pixels. Keep simulation coordinates continuous until presentation.
    public sealed class SurfaceView
    {
        public static readonly Color Ice=new Color32(68,255,255,255), Rose=new Color32(255,24,91,255),
            Ember=new Color32(255,182,45,255), Ink=new Color32(11,7,28,255);
        readonly Transform root;
        readonly Camera cam;
        public bool ShowMeter {get;set;}
        readonly PixelViewport viewport;
        public void Dispose()
        {
            foreach(var band in bands)Object.Destroy(band);

            if(sceneryMaterial)Object.Destroy(sceneryMaterial);
            stage.Dispose();enemies.Dispose();viewport.Dispose();
        }
        readonly Dictionary<string,Sprite> art=new Dictionary<string,Sprite>(System.StringComparer.OrdinalIgnoreCase);
        readonly List<SpriteRenderer> draw=new List<SpriteRenderer>();
        Material spriteMaterial;
        readonly EnemyView enemies;
        readonly StageView stage;
        internal RegionRoute Route {get;set;}
        internal int DrawCount=>used;
        internal void ClipSince(int first,Material material)
        {
            for(int i=first;i<used;i++)draw[i].sharedMaterial=material;
        }
        internal void FadeSince(int first,float opacity)
        {
            for(int i=first;i<used;i++)
            {
                var c=draw[i].color;
                c.a*=opacity;
                draw[i].color=c;
            }
        }
        internal bool HasArt(string key)=>art.ContainsKey(key);
        internal Vector2 Offset=>offset;
        readonly SoundBoard sound;
        readonly ParticleSystem sparks;
        readonly Transform heroRoot;
        readonly Costume costume,legs,torso,hair,swordLayer,pistolLayer;
        float reloadPose,parryPose;
        float speedScale;
        float transition;
        string entry;
        readonly Light2D flash;
        readonly List<Piece> shards=new List<Piece>();
        readonly string[] run={"run0","run1","run2","run3","run4","run5","run6","run7"};
        readonly string[] bursts={"Burst0","Burst1","Burst2","Burst3","Burst4","Burst5"};
        float shake,recoil,land,hang,blink,stop;
        float lastFoot;
        int used,oldUse,damage,ammo,swing,chain;
        bool airborne,sliding;
        float shot;
        Vector2 muzzle;
        Vector2 offset;
        float dt;
        static readonly int[] BothSides={-1,1};
        struct Piece { public Vector2 pos,v; public float age,life,angle; public Color color; public string image; }
        internal SurfaceView(Transform parent,SoundBoard audio,UnitCatalog catalog)
        {
            root=new GameObject("Surface • 480 × 270").transform;
            root.SetParent(parent,false);
            heroRoot=new GameObject("Runner").transform;
            heroRoot.SetParent(root,false);
            costume=new Costume(heroRoot,"Hero");
            legs=new Costume(heroRoot,"Legs");
            torso=new Costume(heroRoot,"Torso");
            hair=new Costume(heroRoot,"Hair");
            swordLayer=new Costume(heroRoot,"Sword");
            pistolLayer=new Costume(heroRoot,"Pistol");
            cam=Camera.main;
            var pixel=cam.GetComponent<PixelPerfectCamera>();
            if(pixel)pixel.enabled=false;
            cam.orthographicSize=270f/64;
            viewport=new PixelViewport(cam,root);
            SwingArt.Build(art);
            sound=audio;
            foreach(var s in Resources.LoadAll<Sprite>("Sprites")) art[s.name]=s;

            RegionArt();
            sceneryMaterial=new Material(Resources.Load<Shader>("RegionEdge"));
            sceneryMaterial.SetVector("_Edge",Vector4.zero);
            stage=new StageView(this);
            enemies=new EnemyView(this,catalog,root,sound);
            var particles=new GameObject("Hot metal");
            particles.transform.SetParent(root,false);
            sparks=particles.AddComponent<ParticleSystem>();
            sparks.Stop();
            var main=sparks.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.gravityModifier=1.6f;
            main.maxParticles=256;
            var emission=sparks.emission; emission.enabled=false;
            var shape=sparks.shape; shape.enabled=false;
            var sr=sparks.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial=new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            sr.sortingLayerName="Effects";
            sparks.Play();
            flash=new GameObject("Muzzle light").AddComponent<Light2D>();
            flash.transform.SetParent(root,false);
            flash.lightType=Light2D.LightType.Point;
            flash.targetSortingLayers=new[]{SortingLayer.NameToID("Actors"),SortingLayer.NameToID("Ground"),SortingLayer.NameToID("Background")};
            flash.pointLightOuterRadius=2.3f;
            flash.color=Ember;
            flash.intensity=0;
        }

        // Source rectangles are specified from the top of the original PNG.
        // Leave the actual files intact. Each band is a view into its parent texture.
        readonly List<Sprite> bands=new();
        void Band(string atlas,string key,int x,int top,int width,int height)
        {
            if(!art.TryGetValue(atlas,out var sheet))return;
            var texture=sheet.texture;
            float scale=texture.width/(atlas=="NR_Near"?1536f:2172f);
            var rect=new Rect(x*scale,texture.height-(top+height)*scale,width*scale,height*scale);
            var sprite=Sprite.Create(texture,rect,new Vector2(.5f,.5f),32,0,SpriteMeshType.FullRect);
            sprite.name=key;
            bands.Add(sprite);
            art[key]=sprite;
        }

        internal static readonly string[] Passengers={
            "Commuter0", "Commuter1", "Commuter2", "Commuter3", "Commuter4", "Commuter5", "Commuter6", "Commuter7", "Commuter8", "Commuter9", "Commuter10", "Commuter11", "Commuter12", "Commuter13"
        };

        Material sceneryMaterial;

        void RegionArt()
        {
            Band("NR_Front","NR_SurfaceFront",85,0,2000,210);
            Band("NR_Front","NR_UndergroundFront",90,235,1990,153);
            Band("NR_Front","NR_TunnelFront",90,410,1990,156);


            Band("NR_Near","NR_Palms",0,0,752,515);

            Band("NR_Near","NR_Gate",0,526,755,498);
            Band("NR_Near","NR_Pipes",780,526,756,498);
        }

        public void Reset()
        {
            stage.Shuffle();
            enemies.Reset();
            shards.Clear(); sparks.Clear();
            swing=damage=chain=ammo=0;
            transition=shot=shake=recoil=land=hang=blink=stop=0;
            entry=null;
            reloadPose=parryPose=0;
            costume.Restart();legs.Restart();torso.Restart();hair.Restart();
            sliding=airborne=false;
        }

        public Vector2 Aim(Vector2 mouse)
        {
            return viewport.Aim(mouse);
        }

        internal static Vector3 World(Vector2 point)=>new Vector3((Mathf.Round(point.x)-240)/32,(135-Mathf.Round(point.y))/32,0);
        internal SpriteRenderer Put(string key,float x,float y,string layer,int order,Color c,float w=0,float h=0,float angle=0)
        {
            if(used>=draw.Count)
            {
                var obj=new GameObject("Sprite");
                obj.transform.SetParent(root,false);
                draw.Add(obj.AddComponent<SpriteRenderer>());
            }
            var s=draw[used++];
            if(!spriteMaterial)spriteMaterial=s.sharedMaterial;
            else if(s.sharedMaterial!=spriteMaterial)s.sharedMaterial=spriteMaterial;
            s.enabled=true;
            s.flipX=false;
            s.sprite=art[key];
            if(key.StartsWith("NR_",System.StringComparison.Ordinal))
                s.sharedMaterial=sceneryMaterial;
            s.sortingLayerName=layer;
            s.sortingOrder=order;
            s.color=c;
            bool hud=layer=="HUD";
            var position=new Vector2(x,y);
            if(hud)position=viewport.HudPoint(position);
            s.transform.SetPositionAndRotation(World(position+offset),Quaternion.Euler(0,0,-angle));
            s.transform.localScale=new Vector3(w==0?1:w/s.sprite.rect.width,h==0?1:h/s.sprite.rect.height,1)*(hud?viewport.HudScale:1);
            return s;
        }

        internal void Line(Vector2 a,Vector2 b,Color c,float width=1,int z=30)
        {
            Vector2 v=b-a;
            if(v.sqrMagnitude<.1f)return;
            Put("Dot",(a.x+b.x)*.5f,(a.y+b.y)*.5f,"Threats",z,c,v.magnitude,width,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
        }

        internal void Glow(Vector2 p,Color c,float size,int order=10) =>
            Put("Aura",p.x,p.y,"Effects",order,c,size,size);
        internal void Spray(Vector2 pos,Color c,int count,float speed=3)
        {
            for(int i=0;i<count;i++)
                sparks.Emit(new ParticleSystem.EmitParams {
                    position=World(pos),velocity=new Vector3(Random.Range(-1f,1f),Random.Range(-.15f,1f))*speed,
                    startLifetime=Random.Range(.1f,.38f),startColor=c,startSize=Random.Range(.025f,.075f)
                },1);
        }

        internal void Break(Vector2 pos,Color metal,float force)
        {
            sound.Play("Blast",pos.x,.63f);
            shake=Mathf.Max(shake,force);
            Spray(pos,metal,22,6);
            shards.Add(new Piece{pos=pos,image="Burst",life=.32f,color=Color.white});
            for(int i=0;i<12;i++)
                shards.Add(new Piece {pos=pos,v=new Vector2(Random.Range(-144,118),Random.Range(-160,-50)),
                    life=Random.Range(.28f,.8f),color=i%3==0?metal:i%2==0?Ink:Color.gray,image="Dot"});
        }

        internal void Shatter(Vector2 p)
        {
            stop=.068f;shake=2.6f;
            sound.Play("Parry",p.x,.85f);
            Spray(p+Vector2.left*9,Ice,18,5);
            for(int i=0;i<4;i++)
                shards.Add(new Piece{pos=p+Vector2.left*10,v=new Vector2(26+i*19,-90+i*13),
                    life=.35f+i*.05f,color=i%2==0?Ice:Color.white,image="Dot"});
        }

        void Debris()
        {
            for(int i=shards.Count-1;i>=0;i--)
            {
                var b=shards[i];
                b.age+=dt;
                if(b.age>=b.life){shards.RemoveAt(i);continue;}
                float t=b.age/b.life;
                if(b.image=="Burst")
                {
                    Glow(b.pos,Ember,130*(1-t));
                    Put(bursts[(int)(6*t)],b.pos.x,b.pos.y,"Effects",19,Color.white);
                }
                else
                {
                    b.v.y+=440*dt;
                    b.pos+=b.v*dt;
                    b.angle+=b.v.x*dt*6;
                    Put("Dot",b.pos.x,b.pos.y,"Effects",21,b.color,5,2,b.angle);
                }
                shards[i]=b;
            }
        }

        public void Frame(float t,Runner h,List<Encounter> waves,Atmosphere mood,bool menu,bool paused,float tempo)
        {
            viewport.Resize(menu?1:Route?.Zoom??1,menu?0:Route?.CameraDrop??0);
            var motion=menu?null:h?.Rules.motion;
            float travel=motion?.At(t)??t;
            speedScale=paused?0:(motion?.Tempo(t)??tempo)/138;
            if(menu)
            {
                costume.Hide();legs.Hide();torso.Hide();hair.Hide();swordLayer.Hide();pistolLayer.Hide();
            }
            used=0;dt=paused?0:Mathf.Min(.05f,Time.unscaledDeltaTime);
            shake=Mathf.Max(0,shake-dt*20);
            offset=paused?Vector2.zero:Random.insideUnitCircle*shake;
            flash.intensity=0;
            stage.City(travel,mood,t,h==null?148:Road.Speed(h.Rules));
            enemies.Begin(dt);
            if(menu)
            {
                Put("run1",371,152,"Actors",4,Color.white,128,128);
                Put("Katana",423,153,"Actors",5,Color.white,104,23,-36);
                Glow(new Vector2(363,185),new Color(.2f,.8f,1,.27f),140);
            }
            else if(h!=null)
            {
                foreach(var e in waves)
                    foreach(var a in e.Actors)
                        if(a.Active) enemies.Draw(e,a,h,speedScale);
                Player(h,travel);
                Debris();
            }
            enemies.End();
            offset=Vector2.zero;
            if(h!=null && !menu)
            {
                stage.Hud(h,ShowMeter);
            }
            for(int i=used;i<oldUse;i++) draw[i].enabled=false;
            oldUse=used;
        }

        static readonly string[] Climb={"Climb0","Climb1","Climb2","Climb3"};
        void Player(Runner h,float t)
        {
            Vector2 p=ScreenPoint(h.Center);
            bool crossing=Route?.Crossing==true;
            if(crossing && Route.TrainExit && !Route.CatchTrain && Route.Progress>=.21f && Route.Progress<.54f)
            {
                costume.Hide();legs.Hide();torso.Hide();hair.Hide();swordLayer.Hide();pistolLayer.Hide();
                int rung=Mathf.FloorToInt(Route.Rise*18)%4;
                Put(Climb[rung],Road.HeroPixel,200-Route.Lift,"Actors",24,Color.white);
                return;
            }
            float lift=crossing?Route.Lift:0;
            p.y-=lift;
            float floor=p.y+(h.Sliding?6:14);
            transition-=dt;
            if(airborne!=h.Jumping)
            {
                sound.Play(h.Jumping?"Jump":"Land",102,.37f);
                if(!h.Jumping){land=.09f; Spray(new Vector2(102,215),Ice,6);}
                entry=h.Jumping?(sliding?"SlideJump":"JumpStart"):"Land";
                transition=.065f;
                airborne=h.Jumping;
            }
            if(sliding!=h.Sliding)
            {
                if(h.Sliding) sound.Play("Slide",102,.35f);
                if(!airborne){entry=h.Sliding?"SlideStart":"SlideEnd";transition=.065f;}
                sliding=h.Sliding;
            }
            if(swing!=h.Swing){swordLayer.Restart();swing=h.Swing;sound.Play("Cut",102,h.Combo==3?.94f:.74f);}
            if(chain<h.Chain)
            {
                parryPose=.075f;stop=h.Combo==3?.078f:.055f;shake=h.Combo==3?3.1f:2.1f;
                sound.Play("Parry",102,.45f);
                Spray(p+Vector2.right*15,Ice,14,5);
            }
            chain=h.Chain;
            if(ammo<h.Ammo && h.Now>.1f)sound.Play("Charge",102,.29f);
            if(h.ReloadEnd>h.Now)reloadPose=.07f;
            else reloadPose-=dt;
            parryPose-=dt;
            ammo=h.Ammo;
            if(damage!=h.Damage)
            {
                damage=h.Damage;blink=.16f;shake=4;
                sound.Play("Damage",102,.8f);
                Spray(p,Rose,12);
            }
            blink-=dt;land-=dt;stop-=dt;recoil-=dt;
            if(!h.Jumping && !sliding && lift<2 && Mathf.Floor(t*2)!=lastFoot)
            { lastFoot=Mathf.Floor(t*2);sound.Play("Step",102,.105f); }
            if(sliding && dt>0) Spray(new Vector2(93,215),Ember,1,1.8f);
            if(stop<=0) hang=t;
            string pose=sliding?"slide":airborne?(h.Motion.State!=Motion.Phase.Rise?"drop":"jump"):land>0?"land":run[(int)(hang*8)%8];
            var tint=h.Now<h.SafeUntil && (int)(h.Now*14)%2==0?Rose:stage.RunnerTint;
            if(!crossing && h.Height<16)
            {
                float contact=1-Mathf.Clamp01(h.Height/16);
                Put("Dot",102,216,"Ground",9,new Color(.03f,.02f,.08f,.65f*contact),sliding?38:24,2);
                Put("Dot",102,217,"Ground",9,new Color(.04f,.02f,.12f,.33f*contact),sliding?46:32,1);
            }
            if(airborne || sliding) Put(pose,94,floor-16,"Actors",21,new Color(.28f,.8f,1,.28f));
            string tag=h.Life<=0?"Death":blink>.09f?"Hurt":h.Motion.State==Motion.Phase.Dive?"Dive":
                transition>0?entry:sliding?"SlideLoop":airborne?(h.Motion.State==Motion.Phase.Rise?"JumpRise":"JumpFall"):"Run";
            if(crossing)
            {
                tag=Route.Pose;
                pose=tag=="JumpRise"?"jump":tag=="JumpFall"?"drop":pose;
            }
            var feet=World(new Vector2(102,floor)+offset);
            if(legs.Pose(tag,feet,tint,speedScale) && torso.Pose(tag,feet,tint,speedScale))
                costume.Hide();
            else
            {
                legs.Hide();torso.Hide();
                if(!costume.Pose(tag,feet,tint,speedScale))Put(pose,102,floor-16,"Actors",24,tint);
            }
            hair.Pose(tag,feet,tint,speedScale);
            if(blink>0)Put("Dot",RightEdge*.5f,135,"Effects",99,new Color(1,.02f,.14f,blink),RightEdge,270);
            if(shot<h.Trace)
            {
                pistolLayer.Restart();shot=h.Trace;recoil=.145f;shake=2.2f;
                float length=costume.Muzzle?costume.Muzzle.localPosition.x*32:22;
                muzzle=p+(h.Impact-p).normalized*length;
                Spray(h.Impact,Ember,8);
                shards.Add(new Piece{pos=p+Vector2.right*8,v=new Vector2(-60,-84),life=.42f,color=Ember,image="Dot"});
                sound.Play("Gun",102,.86f);
            }
            Vector2 dir=(h.Aim-p).normalized;
            string blade=parryPose>0?"Parry":h.Cutting?"Slash"+h.Combo:"Idle";
            bool customBlade=swordLayer.Pose(blade,World(p+offset),tint,speedScale,h.Cutting?"Slash":"Idle");
            if(h.Cutting && !customBlade)
            {
                float f=1-Mathf.Clamp01((h.SlashEnd-h.Now)/h.Rules.slashBeats);
                // Fast leading edge, then linger in the follow-through.
                int frame=Mathf.Min(4,(int)(Mathf.Sqrt(f)*5));
                Put(SwingArt.Keys[h.Combo-1,frame],p.x,p.y,"Actors",34,Color.white);
            }
            else if(!customBlade)
            {
                float recovery=Mathf.InverseLerp(h.SlashEnd,h.SwordReady,h.Now);
                float settle=h.CanSlash?0:1-Mathf.SmoothStep(0,1,recovery);
                float finish=h.Combo==1?56:h.Combo==2?-72:9;
                float angle=Mathf.Lerp(-28,finish,settle);
                float x=Mathf.Lerp(-10,14,settle);
                float y=Mathf.Lerp(4,Mathf.Sin(finish*Mathf.Deg2Rad)*13,settle);
                Put("Katana",p.x+x,p.y+y,"Actors",settle>.5f?33:20,
                    h.CanSlash?Color.white:new Color(.65f,.7f,.82f),0,0,angle);
            }
            {
                float kick=Mathf.Clamp01(recoil/.145f);
                float sign=dir.x<0?-1:1;
                float rot=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg+0;
                float reach=costume.Grip?costume.Grip.localPosition.x*32+3:10;
                Vector2 grip=p+dir*(reach-5*kick);
                Line(p,grip,Ink,3,1);
                pistolLayer.Rotate(rot);
                if(!pistolLayer.Pose(recoil>0?"Shoot":reloadPose>0?"Reload":"Idle",World(grip+offset),tint,speedScale,"Idle"))
                    Put("HandCannon",grip.x,grip.y,"Actors",32,h.Now>=h.Ready?Color.white:Color.gray,24,12*sign,rot);
                if(h.Ammo==0)Glow(grip,Ember,14+20*Mathf.Pow(1-Mathf.Repeat(t,1),4));
                // Small open aiming brackets are the weapon sight.
                foreach(int s in BothSides)
                    Line(h.Aim+Vector2.right*s*3,h.Aim+Vector2.right*s*6,h.Now<h.Miss?Rose:Color.white);
            }
            if(recoil>0)
            {
                Vector2 ray=h.Impact-muzzle;
                flash.transform.position=World(muzzle);
                flash.intensity=recoil*20;
                if(recoil>.07f)
                {
                    Put("Flash",muzzle.x+ray.normalized.x*10,muzzle.y+ray.normalized.y*10,"Effects",44,Color.white,0,0,Mathf.Atan2(ray.y,ray.x)*Mathf.Rad2Deg);
                    Line(muzzle,h.Impact,Ember,2);
                    Line(muzzle,h.Impact,Color.white,1,32);
                }
                Glow(muzzle,Ember,recoil*570);
            }
        }
    }
}
