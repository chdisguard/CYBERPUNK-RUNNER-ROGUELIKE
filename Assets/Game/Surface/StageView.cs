using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using static Neon.Surface.SurfaceView;
using static Neon.Surface.Runner;
using static Neon.Surface.StageSpace;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    internal sealed class StageView
    {
        readonly SurfaceView view;
        static readonly int[] BothSides={-1,1};
        readonly Scenery scenery;
        public StageView(SurfaceView view){this.view=view;scenery=new Scenery(view);}
        public Color RunnerTint=>scenery.RunnerTint;
        public void Shuffle()=>scenery.Shuffle();

        public void Hud(Runner h,bool showMeter)
        {
                if(view.Route?.Up==true)Arrow(1,h.Now);
                if(view.Route?.Down==true)Arrow(-1,h.Now);
                if(showMeter)Metronome(h.Rhythm);
                for(int i=0;i<h.Rules.health;i++)
                    view.Put("Dot",16+i*9,13,"HUD",2,i<h.Life?Rose:Ink,7,5,-12);
                for(int i=0;i<3;i++)
                    view.Put("Dot",17+10*i,23,"HUD",3,i<h.Ammo?Ember:Ink,7,4,-12);
        }

        readonly RegionSettings fallback=new();
        static readonly string[] Names={"Surface","Underground","Tunnel","Carriage","Bridge"};
        static readonly string[] Floors={"SurfaceFloor","UndergroundFloor","TunnelFloor","CarriageFloor","BridgeFloor"};
        static readonly string[] Fronts={"SurfaceFront","UndergroundFront","TunnelFront","CarriageFront","BridgeFront"};
        static readonly Color Steel=new Color32(62,59,91,255),Rim=new Color32(108,105,145,255);
        Material left,right;
        public void Dispose()
        {
            if(left)Object.Destroy(left);
            if(right)Object.Destroy(right);
        }

        public void City(float t,Atmosphere mood,float beat,float roadSpeed)
        {
            float pulse=Mathf.Pow(1-Mathf.Repeat(beat,1),4);
            float light=Mathf.Clamp(.78f+.10f*mood.Energy+.04f*mood.Bass,.75f,.95f);
            scenery.Emission=.78f+.18f*mood.Energy+.25f*pulse;
            var route=view.Route;
            var region=route?.Current??Region.Surface;
            if(route==null || !route.Crossing)
            {
                Scene(region,t,roadSpeed,light,0,null,false);
                if(region==Region.Underground && route!=null && route.Choosing)
                    Parked(route.StationDoor,0,route.Approach);
                return;
            }

            // Slide the floor edges past the runner. The camera follows the
            // vertical displacement while the runner jumps above the connection.
            float p=route.Progress;
            float travel=route.Travel;
            float approach=Mathf.Max(0,1-p/.29f);
            float runOut=Mathf.Max(0,(p-.87f)/.13f);
            float span=roadSpeed*route.Settings.fadeBeats*.72f;
            float start=Road.HeroPixel-travel*span+approach*RightEdge-runOut*170,finish=start+span;
            float height=route.Boarding?0:route.Descending?270:-270;
            float y=-height*travel;

            if(!left)
            {
                var shader=Resources.Load<Shader>("RegionEdge");
                left=new Material(shader);right=new Material(shader);
            }
            if(route.TrainExit){TrainExit(route,t,roadSpeed,light);return;}
            if(route.Boarding || route.PlatformDrop){StationExit(route,t,roadSpeed,light);return;}
            left.SetVector("_Edge",new Vector4(start,-1,0,0));
            right.SetVector("_Edge",new Vector4(finish,1,0,0));
            Scene(route.Previous,t,roadSpeed,light,y,left,route.Boarding);
            Scene(region,t,roadSpeed,light,y+height,right,route.Boarding);
            if(route.Previous==Region.Underground && route.Current==Region.Surface)
                Parked(210-p*span,y,1-Mathf.SmoothStep(0,1,p/.36f));
            if(route.Stairs)
            {
                float gate=height>0?start:finish;
                float upper=height>0?y:y+height;
                if(view.HasArt("NR_Gate"))
                    view.Put("NR_Gate",gate,161+upper,"Background",23,Color.white,176,116);
                else view.Put("MetroGate",gate,135+upper,"Background",23,Color.white,480,270);
                int n=Mathf.Max(12,Mathf.RoundToInt(span/13));
                for(int i=0;i<n;i++)
                {
                    float f=(i+.5f)/n,x=start+span*f,top=216+y+height*f;
                    if(x< -18 || x>RightEdge || top>280)continue;
                    view.Put("Dot",x,top+42,"Ground",4,Ink,span/n+2,84);
                    view.Put("Dot",x,top+6,"Ground",5,Steel,span/n+1,12);
                    view.Put("Dot",x,top+1,"Ground",6,i%4==0?Ember:Rim,span/n+1,2);
                    if(i%4==0)view.Put("Dot",x,top-12,"Background",24,Steel,3,28);
                }
                float angle=Mathf.Atan2(height,span)*Mathf.Rad2Deg;
                view.Put("Dot",start+span/2,189+y+height/2,"Background",25,Ice,
                    Mathf.Sqrt(span*span+height*height),2,angle);
            }
            else
            {
                // Departure lip and the approaching railcar nose.
                Lip(start,216+y,-1,route.Previous==Region.Carriage);
                Lip(finish,216+y+height,1,region==Region.Bridge);
            }
        }

        void Lip(float x,float y,int side,bool train)
        {
            view.Put("Dot",x+side*9,y+33,"Ground",4,Steel,18,66);
            view.Put("Dot",x+side*10,y+2,"Ground",5,Ember,22,4);
            if(!train)return;
            view.Put("Dot",x+side*38,y+32,"Ground",5,Ink,58,25);
            view.Put("Dot",x+side*39,y+31,"Ground",6,new Color(.18f,.55f,.61f),48,18);
            view.Put("Dot",x+side*5,y+18,"Ground",7,Ice,5,8);
        }

        // Layout is in reference pixels, independent of atlas resolution.
        readonly struct Strip
        {
            public readonly string Name;
            public readonly float Width,Height,Center,Period;
            public Strip(string name,float width,float height,float center,float period=0)
            {
                Name=name;Width=width;Height=height;Center=center;
                Period=period>0?period:width;
            }
        }

        static readonly Strip[] Backdrops={
            new("NR_Surface",810,270,135),new("NR_Underground",480,270,135),
            new("Bore",480,270,135),new("NR_Carriage",196,110,162),
            new("NR_Bridge",480,270,135)
        };
        static readonly string[] Decks={"SurfaceDeck","UndergroundDeck","TrackBed","CarriageDeck","BridgeDeck"};
        static readonly Strip[] Rails={
            new("NR_SurfaceFront",322,34,258,525),new("NR_UndergroundFront",343,27,261,570),
            new("NR_TunnelFront",358,29,260,464)
        };

        void StripAt(Strip strip,float scroll,float y,string layer,int order,Color color,Material edge)
        {
            int tile=Mathf.FloorToInt(scroll/strip.Period);
            float first=strip.Width*.5f-Mathf.Repeat(scroll,strip.Period);
            for(float x=first;x<RightEdge+strip.Width*.5f;x+=strip.Period,tile++)
            {
                var sr=view.Put(strip.Name,x,y+strip.Center,layer,order,color,strip.Width,strip.Height);
                sr.flipX=strip.Name!="NR_Surface" && strip.Name!="NR_Underground" && strip.Period==strip.Width && (tile&1)!=0;
                if(edge)sr.sharedMaterial=edge;
            }
        }

        void Scene(Region area,float t,float speed,float light,float y,Material edge,bool doorway,bool skyOnly=false)
        {
            int id=(int)area;
            var settings=view.Route?.Settings??fallback;
            var tint=new Color(light,light,light+.045f);

            Material wall=doorway?edge:null;
            bool generated=view.HasArt(Backdrops[id].Name);
            if(area==Region.Carriage)
            {
                var shell=view.Put("Dot",RightEdge*.5f,172+y,"Skyline",-1,Ink,RightEdge,344);
                if(wall)shell.sharedMaterial=wall;
                // Undercarriage remains in frame when the camera drops below the floor.
                for(float x=80-Mathf.Repeat(t*speed,160);x<RightEdge+80;x+=160)
                {
                    var box=view.Put("Dot",x,289+y,"Ground",1,Steel,105,19);
                    var rim=view.Put("Dot",x,299+y,"Ground",2,Rim,102,1);
                    if(edge){box.sharedMaterial=edge;rim.sharedMaterial=edge;}
                }
                StripAt(new Strip("Overhead",320,40,103),t*speed*.8f,y,"Background",1,Color.white,wall);
                StripAt(new Strip("Overhead",320,40,272),t*speed,y,"Ground",2,new Color(.6f,.63f,.78f),edge);
            }
            if(generated)
            {
                var shade=area switch {Region.Carriage=>.57f,Region.Surface=>.72f,Region.Bridge=>1f,Region.Underground=>.72f,_=>.87f};
                StripAt(Backdrops[id],t*settings.Speed(area),y,"Skyline",skyOnly?-5:0,
                    new Color(tint.r*shade,tint.g*shade,tint.b*shade),wall);
            }
            else Tile(Names[id],t*settings.Speed(area),y,"Skyline",skyOnly?-5:0,tint,wall);
            scenery.Draw(area,t,speed,y,doorway || area==Region.Carriage?edge:null,settings);
            if(area==Region.Bridge)
            {
                if(!skyOnly)Roof(t,speed,y,edge);
                return;
            }
            var deck=new Strip(Decks[id],480,54,243);
            if(view.HasArt(deck.Name))StripAt(deck,t*speed,y,"Ground",1,Color.white,edge);
            else Tile(Floors[id],t*speed,y,"Ground",0,Color.white,edge);
            if(area!=Region.Surface)return;
            // Keep the lower edge open. Pass short sections of railing in the foreground.
            if(view.HasArt(Rails[id].Name))
                StripAt(Rails[id],t*speed*1.28f,y,"Foreground",1,new Color(.72f,.7f,.89f,.82f),edge);
            else Tile(Fronts[id],t*speed*1.28f,y,"Foreground",1,Color.white,edge);
        }

        void Train(float nose,float roof,float opacity,bool cab=true)
        {
            if(opacity<=0)return;
            var tint=new Color(1,1,1,opacity);
            float x=nose-96;
            if(x>RightEdge+96)x-=192*Mathf.Floor((x-RightEdge-96)/192);
            for(;x>=-96;x-=192)
            {
                bool front=cab && Mathf.Abs(x-(nose-96))<.5f;
                view.Put(front?"Cab":"Coach",x,roof+46,"Ground",9,tint,192,92);
                if(front)view.Put("Aura",nose+8,roof+53,"Ground",10,new Color(1,.58f,.25f,.54f*opacity),76,29);
            }
        }

        void Parked(float door,float y,float opacity)
        {
            if(opacity<=0)return;
            // Cutaway at the open vestibule. Both sill and platform share the same baseline.
            var tint=new Color(.86f,.86f,1,opacity);
            for(float x=door-192*Mathf.Ceil((door+96)/192);x<RightEdge+96;x+=192)
            {
                view.Put("Coach",x,181+y,"Background",20,tint,192,92);
                view.Put("OpenDoor",x,175+y,"Background",21,tint,56,78);
                view.Put("Aura",x,202+y,"Background",22,new Color(.25f,.77f,1,.29f*opacity),62,49);
            }
        }

        void StationExit(RegionRoute r,float t,float speed,float light)
        {
            float p=r.Progress;
            if(r.Boarding)
            {
                float door=Mathf.Lerp(210,-98,Mathf.SmoothStep(0,1,r.Phase(0,.82f)));
                Scene(Region.Underground,t,speed,light,0,null,false);
                Parked(door,0,1);
                int start=view.DrawCount;
                Scene(Region.Carriage,t,speed,light,0,null,false);
                view.FadeSince(start,Mathf.SmoothStep(0,1,r.Phase(.24f,.68f)));
                return;
            }
            float fall=Mathf.SmoothStep(0,1,r.Travel);
            float edge=p<.32f?Mathf.Lerp(RightEdge+50,Road.HeroPixel,p/.32f):Road.HeroPixel-(p-.32f)*speed*r.Duration;
            left.SetVector("_Edge",new Vector4(edge,-1,0,0));
            right.SetVector("_Edge",new Vector4(edge,1,0,0));
            Scene(Region.Underground,t,speed,light,-44*fall,left,true);
            Parked(210-p*speed*r.Duration,-44*fall,1-Mathf.SmoothStep(0,1,r.Phase(.03f,.32f)));
            Scene(Region.Tunnel,t,speed,light,44*(1-fall),right,true);
            if(edge>-30 && edge<RightEdge+30)
            {
                view.Put("TunnelRib",edge+8,108,"Background",26,Color.white,48,216);
                Lip(edge,216-44*fall,-1,false);
            }
        }

        void TrainExit(RegionRoute r,float t,float speed,float light)
        {
            float rise=80*r.Rise;
            float day=r.ExitLight;
            float p=r.Progress;
            float railY=216+rise;
            Scene(Region.Bridge,t,speed,light,0,null,false,true);
            int interior=view.DrawCount;
            if(r.CatchTrain)
            {
                view.Put("Dot",RightEdge*.5f,45,"Skyline",-2,Ink,RightEdge,100);
                Scene(Region.Tunnel,t,speed,light,rise,null,false);
            }
            else
            {
                // The cutaway follows the end ladder up to a hatch in the roof.
                Scene(Region.Carriage,t,speed,light,rise,null,false);
                view.FadeSince(interior,1-Mathf.SmoothStep(0,1,r.Phase(.22f,.62f)));
                float hatch=Road.HeroPixel+speed*r.Duration*(Mathf.Max(0,.21f-p)-Mathf.Max(0,p-.54f));
                float exit=1-Mathf.SmoothStep(0,1,r.Phase(.53f,.68f));
                view.Put("Hatch",hatch,railY-47,"Ground",15,new Color(1,1,1,exit),46,104);
                view.Put("Aura",hatch,railY-93,"Ground",16,new Color(.31f,.8f,1,.36f),66,55);
            }
            if(r.CatchTrain)view.FadeSince(interior,1-day);
            float front;
            if(r.CatchTrain)
            {
                // The nose crosses the runner near the apex, before the tunnel mouth.
                float chase=Mathf.Max(1340,RightEdge+730);
                front=102+(p-.315f)*chase;
                if(p>.68f)
                {
                    float d=r.Phase(.68f,1);
                    float end=RightEdge+320-Mathf.Repeat((t+(1-p)*r.Duration)*speed,192);
                    float start=102+(.68f-.315f)*chase;
                    float target=end+192*Mathf.Round((start-end+96)/192);
                    front=Mathf.Lerp(start,target,d)+d*(1-d)*((1-d)*(chase*.32f-target+start)+d*(target-start+speed*.32f*r.Duration));
                }
                Train(front,railY-80,1);
                if(p>.53f && p<.98f)
                {
                    float portal=Mathf.Lerp(RightEdge+72,-72,r.Phase(.53f,.98f));
                    view.Put("TunnelRib",portal,109,"Background",29,Color.white,59,256);
                    view.Put("Aura",portal+18,100,"Background",30,new Color(.68f,.57f,1,.42f),88,262);
                }
            }
            else
            {
                float emerge=Mathf.SmoothStep(0,1,r.Phase(.32f,.54f));
                float motion=Mathf.Max(0,p-.54f)*r.Duration*speed;
                float endTime=t+(1-p)*r.Duration;
                front=RightEdge+320-Mathf.Repeat(endTime*speed,192)+.46f*r.Duration*speed-motion;
                Train(front,railY-80,emerge,false);
            }
        }

        void Roof(float t,float speed,float y,Material edge)
        {
            float nose=RightEdge+320-Mathf.Repeat(t*speed,192);
            int start=view.DrawCount;
            Train(nose,216+y,1,false);
            if(edge)view.ClipSince(start,edge);
        }

        void Tile(string key,float scroll,float y,string layer,int order,Color tint,Material material)
        {
            if(!view.HasArt(key))return;
            for(float x=240-Mathf.Repeat(scroll,480);x<RightEdge+240;x+=480)
            {
                var sr=view.Put(key,x,135+y,layer,order,tint,480,270);
                if(material)sr.sharedMaterial=material;
            }
        }

        void Arrow(int direction,float beat)
        {
            float x=Mathf.Round(Road.Width*.8f);
            float y=(direction<0?163:69)-direction*Mathf.Round(2*Mathf.Sin(beat*2*Mathf.PI));
            bool selected=view.Route.Choice==direction;
            var color=selected?Ember:Ice;
            view.Put("Aura",x,y,"HUD",8,new Color(color.r,color.g,color.b,.32f),29,23);
            foreach(int side in BothSides)
            {
                view.Put("Dot",x+side*3,y,"HUD",9,Ink,10,4,direction*side*36);
                view.Put("Dot",x+side*3,y,"HUD",10,color,8,2,direction*side*36);
            }
            if(selected)view.Put("Dot",x,y+direction*5,"HUD",11,Ember,3,3);
        }

        void Metronome(PerfectRun rhythm)
        {
            float cx=Mathf.Round(Road.Width*.5f);
            const float y=250;
            float phase=rhythm.Phase;
            float pulse=Mathf.Pow(1-phase,5);
            Color tint=rhythm.Active?Ember:Ice;
            view.Put("Dot",cx,y,"HUD",0,new Color(.035f,.02f,.11f,.76f),164,16);
            view.Put("Dot",cx,y,"HUD",1,new Color(.32f,.48f,.65f,.55f),150,1);
            foreach(int side in BothSides)
            {
                for(int j=1;j<=4;j++)
                    view.Put("Dot",cx+side*j*18,y,"HUD",2,new Color(.53f,.7f,.88f,.7f),1,j==4?7:3);
                if(phase<.12f)
                    view.Put("Dot",cx+side*phase*12,y,"HUD",4,new Color(1,1,1,1-phase/.12f),2,11);
                for(int i=0;i<2;i++)
                {
                    float d=(1-phase+i)*36;
                    view.Put("Dot",cx+side*d,y,"HUD",4,i==0?Color.white:tint,2,i==0?11:7);
                }
            }
            view.Put("Aura",cx,y,"HUD",3,new Color(tint.r,tint.g,tint.b,.38f+.6f*pulse),27,27);
            for(int i=0;i<32;i++)
            {
                float angle=i*Mathf.PI/16;
                view.Put("Dot",cx+6*Mathf.Sin(angle),y-6*Mathf.Cos(angle),"HUD",5,
                    i<rhythm.Progress*32?tint:Color.white,1,1);
            }
            view.Put("Dot",cx,y,"HUD",6,tint,2+pulse*5,2+pulse*5,45);
        }

    }
}
