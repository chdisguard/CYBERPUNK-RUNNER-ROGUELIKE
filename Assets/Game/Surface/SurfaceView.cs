using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Neon.Surface.Runner;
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
        public static float RightEdge=>Mathf.Max(480,270f*Screen.width/Mathf.Max(1,Screen.height))+80;
        public void Dispose()=>viewport.Dispose();
        readonly Dictionary<string,Sprite> art=new Dictionary<string,Sprite>(System.StringComparer.OrdinalIgnoreCase);
        readonly List<SpriteRenderer> draw=new List<SpriteRenderer>();
        readonly Dictionary<Actor,UnitSkin> models=new Dictionary<Actor,UnitSkin>();
        readonly HashSet<Actor> alive=new HashSet<Actor>();
        readonly List<Actor> retire=new List<Actor>();
        readonly Dictionary<Kind,UnitSkin> templates=new Dictionary<Kind,UnitSkin>();
        readonly Dictionary<Actor,int> lastHealth=new Dictionary<Actor,int>();
        readonly SoundBoard sound;
        readonly ParticleSystem sparks;
        readonly Transform heroRoot;
        readonly Costume costume,legs,torso,hair,swordLayer,pistolLayer;
        float reloadPose,parryPose;
        readonly Dictionary<Kind,RuntimeAnimatorController> overrides=new();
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
        public SurfaceView(Transform parent,SoundBoard audio)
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
            foreach(var s in Resources.LoadAll<Sprite>("Surface")) art[s.name]=s;
            foreach(var prefab in Resources.LoadAll<GameObject>("Runners"))
            {
                var skin=prefab.GetComponent<UnitSkin>();
                templates[skin.kind]=skin;
                overrides[skin.kind]=Resources.Load<RuntimeAnimatorController>("Costumes/"+skin.kind);
            }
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

        public void LoadStats(Balance rules)
        {
            foreach(var item in templates)
            {
                rules.hp[(int)item.Key]=item.Value.health;
                rules.radius[(int)item.Key]=item.Value.aimRadius;
            }
        }

        public void Reset()
        {
            foreach(var model in models.Values) Object.Destroy(model.gameObject);
            models.Clear(); lastHealth.Clear(); shards.Clear(); sparks.Clear();
            swing=damage=chain=ammo=0;
            transition=shot=shake=recoil=land=hang=blink=stop=0;
            entry=null;
            reloadPose=parryPose=0;
            costume.Restart();legs.Restart();torso.Restart();hair.Restart();
            sliding=airborne=false;
        }

        public static Vector2 ScreenPoint(Vector2 p) =>
            new Vector2(102+p.x-X+Mathf.Max(0,p.x-X-40)*.68f,
                216+p.y-Floor-Mathf.Max(0,100-p.y)*.65f);
        public Vector2 Aim(Vector2 mouse)
        {
            return viewport.Aim(mouse);
        }

        static Vector3 World(Vector2 point)=>new Vector3((Mathf.Round(point.x)-240)/32,(135-Mathf.Round(point.y))/32,0);
        SpriteRenderer Put(string key,float x,float y,string layer,int order,Color c,float w=0,float h=0,float angle=0)
        {
            if(used>=draw.Count)
            {
                var obj=new GameObject("Sprite");
                obj.transform.SetParent(root,false);
                draw.Add(obj.AddComponent<SpriteRenderer>());
            }
            var s=draw[used++];
            s.enabled=true;
            s.sprite=art[key];
            s.sortingLayerName=layer;
            s.sortingOrder=order;
            s.color=c;
            s.transform.SetPositionAndRotation(World(new Vector2(x,y)+offset),Quaternion.Euler(0,0,-angle));
            s.transform.localScale=new Vector3(w==0?1:w/s.sprite.rect.width,h==0?1:h/s.sprite.rect.height,1);
            return s;
        }

        void Line(Vector2 a,Vector2 b,Color c,float width=1,int z=30)
        {
            Vector2 v=b-a;
            if(v.sqrMagnitude<.1f)return;
            Put("Dot",(a.x+b.x)*.5f,(a.y+b.y)*.5f,"Threats",z,c,v.magnitude,width,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
        }

        void Glow(Vector2 p,Color c,float size,int order=10) =>
            Put("Aura",p.x,p.y,"Effects",order,c,size,size);
        void Spray(Vector2 pos,Color c,int count,float speed=3)
        {
            for(int i=0;i<count;i++)
                sparks.Emit(new ParticleSystem.EmitParams {
                    position=World(pos),velocity=new Vector3(Random.Range(-1f,1f),Random.Range(-.15f,1f))*speed,
                    startLifetime=Random.Range(.1f,.38f),startColor=c,startSize=Random.Range(.025f,.075f)
                },1);
        }

        void Break(Vector2 pos,Color metal,float force)
        {
            sound.Play("Blast",pos.x,.63f);
            shake=Mathf.Max(shake,force);
            Spray(pos,metal,22,6);
            shards.Add(new Piece{pos=pos,image="Burst",life=.32f,color=Color.white});
            for(int i=0;i<12;i++)
                shards.Add(new Piece {pos=pos,v=new Vector2(Random.Range(-144,118),Random.Range(-160,-50)),
                    life=Random.Range(.28f,.8f),color=i%3==0?metal:i%2==0?Ink:Color.gray,image="Dot"});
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

        void City(float t,Atmosphere mood,float beat,float roadSpeed)
        {
            float pulse=Mathf.Pow(1-Mathf.Repeat(beat,1),4);
            float light=.48f+.18f*mood.Energy+.14f*pulse+.12f*mood.Bass;
            Put("Dusk",RightEdge/2,132,"Skyline",0,new Color(light,light,light+.16f),RightEdge+16,300);
            for(int j=0;j<RightEdge/480+1;j++)
            {
                float x=240-Mathf.Repeat(t*7,480)+480*j;
                Put("Middle",x,165,"Background",0,new Color(.51f,.53f,.72f,.87f));
                Put("Near",240-Mathf.Repeat(t*23,480)+480*j,196,"Background",2,new Color(.68f,.65f,.91f));
                Put("Aura",x-55,159,"Background",1,new Color(.8f,.07f,.45f,.25f+light*.45f),96,150);
            }
            for(int j=0;j<4;j++)
            {
                float x=510-Mathf.Repeat(t*(10+j*3)+j*154,550);
                Put("Car0",x,43+j*18,"Skyline",1,new Color(.32f,.28f,.52f),19,8);
            }
            for(int i=0;i<RightEdge/124+1;i++) Put("road",62+i*124-Mathf.Repeat(t*roadSpeed,124),246,"Ground",0,Color.white);
            for(int i=0;i<9;i++)
                Put("Dot",Mathf.Repeat(i*79-t*193,515),241+i%3*9,"Foreground",5,
                    new Color(.28f,.53f,1,.21f),25+4*i,1);
        }

        public void Frame(float t,Runner h,List<Encounter> waves,Atmosphere mood,bool menu,bool paused,float tempo)
        {
            viewport.Resize();
            speedScale=paused?0:tempo/138;
            if(menu)
            {
                costume.Hide();legs.Hide();torso.Hide();hair.Hide();swordLayer.Hide();pistolLayer.Hide();
            }
            used=0;dt=paused?0:Mathf.Min(.05f,Time.unscaledDeltaTime);
            shake=Mathf.Max(0,shake-dt*20);
            offset=paused?Vector2.zero:Random.insideUnitCircle*shake;
            flash.intensity=0;
            City(t,mood,t,h==null?148:Road.Speed(h.Rules));
            alive.Clear();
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
                        if(a.Active) Enemy(e,a,h,tempo,paused);
                Player(h,t);
                Debris();
            }
            retire.Clear();
            foreach(var pair in models)
                if(!alive.Contains(pair.Key)){Object.Destroy(pair.Value.gameObject);retire.Add(pair.Key);}
            foreach(var a in retire){models.Remove(a);lastHealth.Remove(a);}
            offset=Vector2.zero;
            if(h!=null && !menu)
            {
                if(ShowMeter)Metronome(h.Rhythm);
                for(int i=0;i<h.Rules.health;i++)
                    Put("Dot",16+i*9,13,"HUD",2,i<h.Life?Rose:Ink,7,5,-12);
                for(int i=0;i<3;i++)
                    Put("Dot",17+10*i,23,"HUD",3,i<h.Ammo?Ember:Ink,7,4,-12);
            }
            for(int i=used;i<oldUse;i++) draw[i].enabled=false;
            oldUse=used;
        }

        void Metronome(PerfectRun rhythm)
        {
            float cx=Mathf.Round(Road.Width*.5f);
            const float y=250;
            float phase=rhythm.Phase;
            float pulse=Mathf.Pow(1-phase,5);
            Color tint=rhythm.Active?Ember:Ice;
            Put("Dot",cx,y,"HUD",0,new Color(.035f,.02f,.11f,.76f),164,16);
            Put("Dot",cx,y,"HUD",1,new Color(.32f,.48f,.65f,.55f),150,1);
            foreach(int side in BothSides)
            {
                for(int j=1;j<=4;j++)
                    Put("Dot",cx+side*j*18,y,"HUD",2,new Color(.53f,.7f,.88f,.7f),1,j==4?7:3);
                if(phase<.12f)
                    Put("Dot",cx+side*phase*12,y,"HUD",4,new Color(1,1,1,1-phase/.12f),2,11);
                for(int i=0;i<2;i++)
                {
                    float d=(1-phase+i)*36;
                    Put("Dot",cx+side*d,y,"HUD",4,i==0?Color.white:tint,2,i==0?11:7);
                }
            }
            Put("Aura",cx,y,"HUD",3,new Color(tint.r,tint.g,tint.b,.38f+.6f*pulse),27,27);
            for(int i=0;i<32;i++)
            {
                float angle=i*Mathf.PI/16;
                Put("Dot",cx+6*Mathf.Sin(angle),y-6*Mathf.Cos(angle),"HUD",5,
                    i<rhythm.Progress*32?tint:Color.white,1,1);
            }
            Put("Dot",cx,y,"HUD",6,tint,2+pulse*5,2+pulse*5,45);
        }

        void Player(Runner h,float t)
        {
            Vector2 p=ScreenPoint(h.Center);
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
            if(swing!=h.Swing){swordLayer.Restart();swing=h.Swing;sound.Play("Cut",102,.55f);}
            if(chain<h.Chain)
            {
                parryPose=.075f;stop=.038f;shake=1.5f;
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
            if(!h.Jumping && !sliding && Mathf.Floor(t*2)!=lastFoot)
            { lastFoot=Mathf.Floor(t*2);sound.Play("Step",102,.105f); }
            if(sliding && dt>0) Spray(new Vector2(93,215),Ember,1,1.8f);
            if(stop<=0) hang=t;
            string pose=sliding?"slide":airborne?(h.Motion.State!=Motion.Phase.Rise?"drop":"jump"):land>0?"land":run[(int)(hang*8)%8];
            var tint=h.Now<h.SafeUntil && (int)(h.Now*14)%2==0? Rose:Color.white;
            if(airborne || sliding) Put(pose,94,floor-16,"Actors",21,new Color(.28f,.8f,1,.28f));
            string tag=h.Life<=0?"Death":blink>.09f?"Hurt":h.Motion.State==Motion.Phase.Dive?"Dive":
                transition>0?entry:sliding?"SlideLoop":airborne?(h.Motion.State==Motion.Phase.Rise?"JumpRise":"JumpFall"):"Run";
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
                int frame=Mathf.Min(4,(int)(f*5));
                Put(SwingArt.Keys[h.Combo-1,frame],p.x,p.y,"Actors",34,Color.white);
            }
            else if(!customBlade)Put("Katana",p.x-10,p.y+4,"Actors",20,Color.white,0,0,-28);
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

        void Prepare(Vector2 p,float remaining,float lead)
        {
            if(remaining>=0 && remaining<lead)Glow(p,Ember,12+24*(1-remaining/lead));
        }

        void Enemy(Encounter e,Actor a,Runner h,float tempo,bool paused)
        {
            Vector2 p=ScreenPoint(a.Pos);
            float t=a.Age;
            int m=e.Plan.Meter;
            if(a.Type==Bolt)
            {
                if(a.Gone)return;
                if(!a.Sound){sound.Play("Bolt",p.x,.28f);a.Sound=true;}
                var prev=ScreenPoint(a.Origin);
                Line(p,p+(prev-p).normalized*11,a.Reflected?Ice:Rose,4);
                Glow(p,a.Reflected?Ice:Rose,24);
                Put("Dot",p.x,p.y,"Threats",37,Color.white,5,3);
                return;
            }
            if(a.Terrain)
            {
                if(a.Gone)return;
                if(a.Type==Gap || a.Type==Pit)
                {
                    float start=p.x-10;
                    float end=p.x+Road.HoleEnd(a.Type);
                    Put("Dot",(start+end)/2,245,"Ground",2,Ink,end-start,60);
                    foreach(float x in new[]{start,end})
                    {Put("Dot",x,243,"Ground",3,Rose,3,56);Glow(new Vector2(x,217),Rose,32);}
                }
                else
                {
                    if(a.Type==Roof)
                    {
                        Put("Dot",p.x,76,"Ground",4,Ink,26,202);
                        for(int y=161;y>-24;y-=28)
                            Put("Block",p.x,y,"Ground",5,new Color(.51f,.46f,.68f),24,28);
                        Put("Dot",p.x,198,"Ground",6,Rose,24,2);
                    }
                    Put("Block",p.x,a.Type==Barrier?204:a.Type==Roof?183:195,"Ground",5,Color.white,24,a.Type==Barrier?24:a.Type==Roof?-30:9);
                }
                return;
            }
            if(a.Gone)
            {
                if(models.TryGetValue(a,out var dead) && a.Health<=0)Break(p,dead.sparks,a.Type==Truck?4:2);
                return;
            }
            alive.Add(a);
            if(!models.TryGetValue(a,out var skin))
            {
                skin=Object.Instantiate(templates[a.Type],root);
                models[a]=skin;
                if(overrides[a.Type])skin.GetComponent<Animator>().runtimeAnimatorController=overrides[a.Type];
                lastHealth[a]=a.Health;
                if(a.Type==Bike)sound.Play("Bike",20,.58f);
                else if(a.Type==Laser || a.Type==Truck)sound.Play("Lock",p.x,.48f);
                else if(a.Type<=Gunner)sound.Play("Drone",p.x,.13f);
            }
            var sr=skin.GetComponent<SpriteRenderer>();
            var anim=skin.GetComponent<Animator>();
            anim.speed=speedScale;
            if(overrides[a.Type] && anim.enabled)
            {
                string state=a.Type==Shell?(a.Open?"Exposed":"Spin"):t<1?"Enter":a.HitUntil>h.Now?"Hurt":"Idle";
                int id=Animator.StringToHash("Base Layer."+state);
                if(anim.HasState(0,id) && anim.GetCurrentAnimatorStateInfo(0).fullPathHash!=id)anim.Play(id);
            }
            if(a.Broken && a.Type==Truck)
            {
                if(anim.enabled)Break(p,Ember,1.7f);
                anim.enabled=false;sr.sprite=skin.broken[(int)(t*8)%4];
            }
            if(lastHealth[a]!=a.Health)
            {
                sound.Play("Hit",p.x,.42f);Spray(p,skin.sparks,10);
                lastHealth[a]=a.Health;
            }
            float rot=0;
            if(a.Type==Car)sr.transform.localScale=Vector3.one*Mathf.Lerp(.38f,1,t/2);
            float lead=skin.warningBeats;
            Vector2 low=ScreenPoint(new Vector2(X,126));
            switch(a.Type)
            {
                case Dart: case Gunner:
                    float contact=a.Type==Dart?e.Plan.Contact+a.Slot:2*m+h.Rules.bursts*3+1;
                    Prepare(p,contact-t,lead+1);
                    if(a.Type==Gunner && t>=m && a.Shots<h.Rules.bursts*2)
                        Line(p,low,new Color(1,.08f,.23f,.65f));
                    break;
                case Bike:
                    if(t<1.88f)Put("Alarm",35,181,"HUD",22,Color.red,20,24);
                    if(a.Shots<6)Prepare(p,4+a.Shots+a.Shots/3-t,lead);
                    break;
                case Turret:
                    if(a.Shots<2)Prepare(p,e.Plan.Contact-1+a.Shots-t,lead);
                    break;
                case Shell:
                    rot=a.Angle;
                    Put("Dot",p.x,p.y,"Actors",8,a.Open?Ice:Ember,6,6,45);
                    for(int i=-4;i<=4;i++)
                    {
                        float r=(rot+19*i)*Mathf.Deg2Rad;
                        Put("Dot",p.x+14*Mathf.Cos(r),p.y-14*Mathf.Sin(r),"Actors",9,
                            i%2==0?Rose:Color.white,3,5,-rot-19*i);
                    }
                    break;
                case Car:
                    if(!a.Broken)Prepare(p+Vector2.left*19,3-t,lead+1);
                    else rot=-9;
                    break;
                case Ninja:
                    if(a.HitUntil>h.Now || t>3)Put("Katana",p.x-10,p.y,"Actors",4,Color.white,0,0,-80+90*Mathf.Clamp01(t-3));
                    break;
                case Cop:
                    if(!a.Waiting)Prepare(p+Vector2.left*9,Mathf.Ceil(a.AttackAge/3)*3-a.AttackAge,lead);
                    if(t<a.OpenUntil){rot=-32;Put("Shell0",p.x-8,p.y,"Actors",4,Color.white,30,39);}
                    break;
                case Laser:
                    if(t>=1 && t<e.Plan.Contact+.45f)
                    {
                        var end=a.Origin+(a.Target-a.Origin).normalized*320;
                        Line(a.Origin,end,Rose,a.Resolved?7:1);
                        if(a.Resolved)Line(a.Origin,end,Color.white,2,35);
                        Glow(a.Origin,Rose,10+42*Mathf.Pow(t/e.Plan.Contact,3));
                    }
                    break;
                case Truck:
                    if(!a.Broken && t<=4.16f)
                    {
                        var start=new Vector2(p.x,195);
                        var end=new Vector2(-20,195);
                        Line(start,end,Rose,t<3?1:7);
                        if(t>=3)Line(start,end,Color.white,2,35);
                        Glow(start,Rose,12+10*t);
                    }
                    break;
            }
            if(a.Type==Laser && t>=1)
            {
                var direction=(a.Target-a.Origin).normalized;
                Line(p,a.Origin+direction*4,Ink,5,21);
                Line(a.Origin,a.Origin+direction*4,Rose,2,22);
            }
            if(a.Falling) rot+=270*(t-a.Next);
            sr.color=h.Now<a.HitUntil?Color.red:Color.white;
            sr.transform.SetPositionAndRotation(World(p+offset),Quaternion.Euler(0,0,rot));
        }
    }
}