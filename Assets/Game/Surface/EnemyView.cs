using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using static Neon.Surface.SurfaceView;
using static Neon.Surface.Runner;
using static Neon.Surface.StageSpace;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    internal sealed class EnemyView
    {
        readonly UnitCatalog catalog;
        readonly Material flash;
        readonly Dictionary<Actor,(int count,float until,Material original)> impacts=new();
        float clock;
        public void Dispose(){if(flash)Object.Destroy(flash);}
        readonly SurfaceView view;
        readonly Transform root;
        readonly SoundBoard sound;
        readonly HashSet<Actor> signalled=new(),signalledDeaths=new();
        void Flash(SpriteRenderer sr,Actor actor,float duration)
        {
            if(!flash || actor.Impacts==0)return;
            if(!impacts.TryGetValue(actor,out var hit))hit=(0,0,sr.sharedMaterial);
            if(hit.count!=actor.Impacts)
            {
                hit=(actor.Impacts,clock+duration,hit.original);
                impacts[actor]=hit;
            }
            sr.sharedMaterial=clock<hit.until?flash:hit.original;
        }
        readonly Dictionary<Actor,UnitSkin> models=new Dictionary<Actor,UnitSkin>();
        readonly HashSet<Actor> alive=new HashSet<Actor>();
        readonly List<Actor> retire=new List<Actor>();
        readonly Dictionary<Actor,int> lastHealth=new Dictionary<Actor,int>();

        public EnemyView(SurfaceView view,UnitCatalog catalog,Transform root,SoundBoard sound)
        {
            var shader=Resources.Load<Shader>("ImpactFlash");
            if(shader)flash=new Material(shader);
            this.view=view;this.catalog=catalog;this.root=root;this.sound=sound;
        }

        public void Reset()
        {
            foreach(var model in models.Values)Object.Destroy(model.gameObject);
            models.Clear();impacts.Clear();signalledDeaths.Clear();lastHealth.Clear();signalled.Clear();alive.Clear();
        }

        public void Begin(float delta){clock+=delta;alive.Clear();}
        public void End()
        {
            retire.Clear();
            foreach(var pair in models)
                if(!alive.Contains(pair.Key) && (!impacts.TryGetValue(pair.Key,out var hit) || clock>=hit.until)){Object.Destroy(pair.Value.gameObject);retire.Add(pair.Key);}
            foreach(var a in retire){models.Remove(a);impacts.Remove(a);signalledDeaths.Remove(a);lastHealth.Remove(a);}
            signalled.RemoveWhere(a=>!alive.Contains(a));
        }

        void Prepare(Vector2 p,float remaining,float lead)
        {
            if(remaining>=0 && remaining<lead)view.Glow(p,Ember,12+24*(1-remaining/lead));
        }

        public void Draw(Encounter e,Actor a,Runner h,float speedScale)
        {
            Vector2 p=ScreenPoint(a.Pos);
            float t=a.Age;
            int m=e.Plan.Meter;
            if(a.Type==Bolt)
            {
                if(a.Gone)return;
                alive.Add(a);
                if(signalled.Add(a))sound.Play("Bolt",p.x,.28f);
                var prev=ScreenPoint(a.Origin);
                view.Line(p,p+(prev-p).normalized*11,a.Reflected?Ice:Rose,4);
                view.Glow(p,a.Reflected?Ice:Rose,24);
                view.Put("Dot",p.x,p.y,"Threats",37,Color.white,5,3);
                return;
            }
            if(a.Terrain)
            {
                if(a.Gone)return;
                if(a.Type==PulseLaser)
                {
                    float remaining=e.Plan.Contact-t;
                    if(remaining>h.Rules.pulseCharge)return;
                    float charge=1-Mathf.Clamp01(remaining/h.Rules.pulseCharge);
                    float cx=Road.Width*.5f;
                    if(remaining>0)
                    {
                        var warning=new Color(1,.18f,.31f,.24f+.61f*charge);
                        view.Put("Dot",cx,p.y,"Threats",12,warning,Road.Width+24,1);
                        for(int side=-1;side<=1;side+=2)
                        {
                            float x=cx+side*cx*(1-charge);
                            view.Put("Dot",x,p.y,"Threats",14,Ember,7,3);
                            view.Glow(new Vector2(x,p.y),Rose,12+16*charge);
                        }
                    }
                    else
                    {
                        view.Put("Dot",cx,p.y,"Threats",12,new Color(1,.03f,.19f,.32f),Road.Width+24,9);
                        view.Put("Dot",cx,p.y,"Threats",13,Rose,Road.Width+24,4);
                        view.Put("Dot",cx,p.y,"Threats",14,Color.white,Road.Width+24,2);
                    }
                    return;
                }
                if(a.Type==Gap || a.Type==Pit)
                {
                    float start=p.x-10;
                    float end=p.x+Road.HoleEnd(a.Type);
                    view.Put("Dot",(start+end)/2,245,"Ground",2,Ink,end-start,60);
                    foreach(float x in new[]{start,end})
                    {view.Put("Dot",x,243,"Ground",3,Rose,3,56);view.Glow(new Vector2(x,217),Rose,32);}
                }
                else
                {
                    if(a.Type==Roof && view.Route?.Current==Region.Carriage)
                    {
                        // Low connecting doors, with the same clearance as a slide.
                        view.Put("Dot",p.x,158,"Ground",4,Ink,26,80);
                        view.Put("Dot",p.x,156,"Ground",5,new Color(.28f,.2f,.34f),21,69);
                        for(int i=0;i<5;i++)view.Put("Dot",p.x,127+i*11,"Ground",6,Ink,19,3);
                        for(int i=-1;i<=1;i++)view.Put("Dot",p.x+i*8,191,"Ground",6,Ember,4,8,-30);
                        view.Put("Dot",p.x,198,"Ground",7,Rose,26,2);
                        return;
                    }
                    if(a.Type==Roof)
                    {
                        view.Put("Dot",p.x,76,"Ground",4,Ink,26,202);
                        for(int y=161;y>-24;y-=28)
                            view.Put("Block",p.x,y,"Ground",5,new Color(.51f,.46f,.68f),24,28);
                        view.Put("Dot",p.x,198,"Ground",6,Rose,24,2);
                    }
                    view.Put("Block",p.x,a.Type==Barrier?204:a.Type==Roof?183:195,"Ground",5,Color.white,24,a.Type==Barrier?24:a.Type==Roof?-30:9);
                }
                return;
            }
            if(a.Gone)
            {
                if(models.TryGetValue(a,out var dead) && a.Health<=0 && signalledDeaths.Add(a))
                {
                    var renderer=dead.GetComponent<SpriteRenderer>();
                    renderer.transform.position=World(p+view.Offset);
                    dead.GetComponent<Animator>().enabled=false;
                    Flash(renderer,a,h.Rules.flashSeconds);
                    view.Break(p,dead.sparks,a.Type==Truck?4:2);
                }
                return;
            }
            alive.Add(a);
            if(!models.TryGetValue(a,out var skin))
            {
                skin=Object.Instantiate(catalog.templates[a.Type],root);
                models[a]=skin;
                if(catalog.overrides[a.Type])skin.GetComponent<Animator>().runtimeAnimatorController=catalog.overrides[a.Type];
                lastHealth[a]=a.Health;
                if(a.Type==Bike)sound.Play("Bike",20,.58f);
                else if(a.Type==Laser || a.Type==Truck)sound.Play("Lock",p.x,.48f);
                else if(a.Type<=Gunner)sound.Play("Drone",p.x,.13f);
            }
            var sr=skin.GetComponent<SpriteRenderer>();
            var anim=skin.GetComponent<Animator>();
            anim.speed=speedScale;
            if(catalog.overrides[a.Type] && anim.enabled)
            {
                string state=a.Type==Shell?(a.Open?"Exposed":"Spin"):t<1?"Enter":a.HitUntil>h.Now?"Hurt":"Idle";
                int id=Animator.StringToHash("Base Layer."+state);
                if(anim.HasState(0,id) && anim.GetCurrentAnimatorStateInfo(0).fullPathHash!=id)anim.Play(id);
            }
            if(a.Broken && a.Type==Truck)
            {
                if(anim.enabled)view.Break(p,Ember,1.7f);
                anim.enabled=false;sr.sprite=skin.broken[(int)(t*8)%4];
            }
            if(lastHealth[a]!=a.Health)
            {
                sound.Play("Hit",p.x,.42f);view.Spray(p,skin.sparks,10);
                lastHealth[a]=a.Health;
            }
            float rot=0;
            if(a.Type==Car)sr.transform.localScale=Vector3.one*Mathf.Lerp(.55f,1,t/h.Rules.carEntry);
            float lead=skin.warningBeats;
            Vector2 low=ScreenPoint(new Vector2(X,126));
            switch(a.Type)
            {
                case Dart: case Gunner:
                    if(e.Plan.Bonus){view.Glow(p,new Color(.12f,1,.28f),32);break;}
                    float contact=a.Type==Dart?e.Plan.DartContact(a.Slot):e.Plan.FinalDive;
                    Prepare(p,contact-t,lead+e.Plan.DiveBeats(a.Slot));
                    if(a.Type==Gunner && t>=m && a.Shots<e.Plan.Shots)
                        view.Line(p,low,new Color(1,.08f,.23f,.65f));
                    break;
                case Bike:
                    if(t<1.88f)view.Put("Alarm",35,181,"HUD",22,Color.red,20,24);
                    if(a.Shots<e.Plan.Shots)Prepare(p,e.Plan.Windup(t,a.Shots,h.Rules),lead);
                    break;
                case Turret:
                    if(a.Shots<e.Plan.Shots)Prepare(p,e.Plan.Windup(t,a.Shots,h.Rules),lead);
                    break;
                case Shell:
                    rot=a.Angle;
                    float untilRam=e.Plan.Contact-a.AttackAge;
                    if(untilRam>0 && untilRam<=h.Rules.shellDiveBeats+.65f)
                    {
                        float charge=1-untilRam/(h.Rules.shellDiveBeats+.65f);
                        view.Glow(p+Vector2.right*12,Color.Lerp(Ember,Rose,charge),19+34*charge);
                    }
                    view.Put("Dot",p.x,p.y,"Actors",8,a.Open?Ice:Ember,6,6,45);
                    for(int i=-4;i<=4;i++)
                    {
                        float r=(rot+19*i)*Mathf.Deg2Rad;
                        view.Put("Dot",p.x+14*Mathf.Cos(r),p.y-14*Mathf.Sin(r),"Actors",9,
                            i%2==0?Rose:Color.white,3,5,-rot-19*i);
                    }
                    break;
                case Car:
                    if(!a.Broken)
                    {
                        float speed=Road.Speed(h.Rules)*h.Rules.carSpeed;
                        float remaining=Road.Distance(e.Start+e.Time,e.Start+a.Start+e.Plan.Contact,h.Rules)/Road.Speed(h.Rules);
                        float dash=(a.FlightX-Road.HeroPixel)/speed;
                        float beam=Mathf.Clamp01((dash+.8f-remaining)/.8f);
                        Vector2 lamp=p+new Vector2(-24,2);
                        view.Glow(lamp,Ember,14+23*beam);
                        view.Put("Dot",lamp.x,lamp.y,"Actors",21,Color.white,6,2);
                        if(remaining<dash)view.Line(p+Vector2.right*22,p+Vector2.right*46,Ice,2);
                    }
                    else rot=-13*(1-Mathf.Clamp01((t-a.CrashAt)/h.Rules.carFall));
                    break;
                case Ninja:
                    if(!a.Disarmed)
                        view.Put("Katana",p.x-10,p.y,"Actors",18,Color.white,0,0,-80+90*Mathf.Clamp01(t-3));
                    else if(signalled.Add(a))
                    {
                        view.Shatter(p);
                    }
                    break;
                case Cop:
                    sr.flipX=p.x>Road.HeroPixel;
                    if(a.Passes<3 && !a.Waiting && !a.Falling && t>=a.OpenUntil)
                    {
                        float left=e.Plan.Grab(a.Passes)-a.AttackAge;
                        float windup=1-Mathf.Clamp01(left/(h.Rules.copWindup+.48f));
                        float facing=sr.flipX?-1:1;
                        bool high=a.Passes%2==0;
                        Vector2 fist=p+new Vector2(facing*(9+windup*9),high?-11:8);
                        rot=facing*windup*(high?-15:18);
                        view.Put("Dot",fist.x,fist.y,"Actors",18,high?Rose:Ember,7,5,rot);
                        if(windup>0)view.Glow(fist,high?Rose:Ember,26*windup);
                        if(left<h.Rules.copWindup)
                            view.Line(p-Vector2.right*facing*11,p-Vector2.right*facing*(11+24*windup),Ice,2);
                    }
                    if(t<a.OpenUntil){rot=-32;view.Put("Shell0",p.x-8,p.y,"Actors",4,Color.white,30,39);}
                    break;
                case Laser:
                    if(t>=1 && t<e.Plan.BeamEnd)
                    {
                        var end=a.Origin+(a.Target-a.Origin).normalized*320;
                        view.Line(a.Origin,end,Rose,a.Resolved?7:1);
                        if(a.Resolved)view.Line(a.Origin,end,Color.white,2,35);
                        view.Glow(a.Origin,Rose,10+42*Mathf.Pow(t/e.Plan.Contact,3));
                    }
                    break;
                case Truck:
                    if(!a.Broken && t<=e.Plan.BeamEnd)
                    {
                        var start=new Vector2(p.x,195);
                        var end=new Vector2(-20,195);
                        view.Line(start,end,Rose,t<e.Plan.Contact?1:7);
                        if(t>=e.Plan.Contact)view.Line(start,end,Color.white,2,35);
                        view.Glow(start,Rose,12+10*t);
                    }
                    break;
            }
            if(a.Type==Laser && t>=1)
            {
                var direction=(a.Target-a.Origin).normalized;
                view.Line(p,a.Origin+direction*4,Ink,5,21);
                view.Line(a.Origin,a.Origin+direction*4,Rose,2,22);
            }
            if(a.Falling) rot+=270*(t-a.Next);
            sr.color=e.Plan.Bonus?new Color(.25f,1,.34f):Color.white;
            Flash(sr,a,h.Rules.flashSeconds);
            sr.transform.SetPositionAndRotation(World(p+view.Offset),Quaternion.Euler(0,0,rot));
        }
    }
}
