using UnityEngine;
using static Neon.Surface.SurfaceView;
using static Neon.Surface.StageSpace;

namespace Neon.Surface
{
    // A block is addressed by its world index, independent of frame rate and pooling.
    internal sealed class Scenery
    {
        readonly SurfaceView view;
        int seed;
        public Scenery(SurfaceView view){this.view=view;Shuffle();}
        public void Shuffle()=>seed=System.Environment.TickCount;

        float Pick(int block,int channel)
        {
            unchecked
            {
                uint x=(uint)(seed+block*73856093+channel*19349663);
                x=(x^(x>>16))*0x7feb352du;
                x=(x^(x>>15))*0x846ca68bu;
                return (x^(x>>16))*(1f/4294967296f);
            }
        }

        static readonly Color Night=new(.43f,.43f,.62f),Blue=new(.33f,.72f,.91f),Amber=new(.95f,.48f,.23f);
        public Color RunnerTint {get;private set;}=Color.white;
        public float Emission {get;set;}=1;
        Material clip;
        float offsetY;
        void Art(string name,float x,float y,float width,float height,Color tint,int z=5,bool flip=false,bool near=false,float angle=0)
        {
            if(x+width<0 || x-width>RightEdge || !view.HasArt(name))return;
            var sprite=view.Put(name,x,y+offsetY,near?"Foreground":"Background",z,tint,width,height,angle);
            sprite.flipX=flip;
            if(clip)sprite.sharedMaterial=clip;
        }

        void Light(float x,float y,float size,Color color,float alpha)
        {
            float influence=Mathf.Clamp01(1-Mathf.Abs(x-Road.HeroPixel)/Mathf.Max(1,size*.7f));
            RunnerTint=Color.Lerp(RunnerTint,color,influence*alpha*.47f);
            color.a=alpha*Emission;
            Art("Aura",x,y,size,size,color,4);
        }

        public void Draw(Region area,float t,float speed,float y,Material edge,RegionSettings settings)
        {
            clip=edge;offsetY=y;
            RunnerTint=area switch
            {
                Region.Underground=>new Color(.91f,.93f,1),
                Region.Tunnel=>new Color(.87f,.85f,.97f),
                Region.Carriage=>new Color(1,.93f,.9f),
                _=>Color.white
            };
            if(area==Region.Bridge){Sky(t,speed);return;}
            if(area==Region.Surface)
            {
                Traffic(t);
                // Hide the facade join behind a service riser rather than reversing signage.
                for(float x=-Mathf.Repeat(t*settings.surfaceSpeed,810);x<RightEdge+40;x+=810)
                {
                    Art("Dot",x,108,18,216,Ink,1);
                    Art("Dot",x+5,108,2,216,Night,2);
                    for(int j=0;j<4;j++)Art("Dot",x,j*52+24,22,4,Night,2);
                    Art("Dot",x,116,3,46,Blue,3);
                    Light(x,116,64,Blue,.3f);
                }
            }
            if(area==Region.Underground || area==Region.Surface)
            {
                Market(t*speed*.72f,t,area==Region.Underground,settings);
                return;
            }
            float scroll=t*speed*(area switch
            {
                Region.Surface=>.64f,Region.Underground=>.55f,
                Region.Tunnel=>.86f,_=>.8f
            });
            float size=area==Region.Carriage?240:area==Region.Tunnel?216:320;
            int first=Mathf.FloorToInt(scroll/size)-1;
            for(int i=first;i*size-scroll<RightEdge+size;i++)
            {
                float x=i*size-scroll+(Pick(i,81)-.5f)*size*.36f;
                float variant=Pick(i,2);
                switch(area)
                {
                    case Region.Tunnel:
                        float rib=x+42+variant*75;
                        Art("TunnelRib",rib,108,48,216,new Color(.72f,.74f,.85f));
                        Light(rib-12,100,45,Rose,.45f);
                        for(int j=0;j<4;j++)
                        {
                            float fall=Mathf.Repeat(t*.46f+Pick(i,30+j),1);
                            Art("Dot",rib+44+j*5,60+151*fall*fall,1,1+fall*4,new Color(.4f,.7f,.86f,.42f));
                        }
                        break;
                    case Region.Carriage:
                        int count=2+(int)(variant*4);
                        float center=x+84+Pick(i,5)*48;
                        Group(i+300,center,212,42,count,false);
                        if(Pick(i,8)>.22f)Group(i+290,x+20,215,44,2,false);
                        break;
                }
            }
            if(area==Region.Carriage)
            {
                float wall=t*settings.carriageSpeed;
                for(float x=98-Mathf.Repeat(wall,196);x<RightEdge+98;x+=196)
                {
                    Art("Dot",x,124,80,2,Amber,4);
                    Light(x,128,64,Amber,.23f);
                    Art("Dot",x+56,169,3,88,Night,5);
                    Art("Dot",x+55,169,1,86,Blue,6);
                }
                float near=t*speed*1.12f;
                for(int i=Mathf.FloorToInt(near/201)-1;i*201-near<RightEdge+60;i++)
                    Group(i+554,i*201-near+Pick(i,4)*99,251,68,1+(int)(Pick(i,9)*3),true);
            }
        }

        static readonly string[] Shops={"Shop0","Shop1","Shop2","Shop3","Shop4","Shop5","Shop6","Shop7","Shop8","Shop9"};
        static readonly Color[] Lamps={Amber,Blue,new(.32f,.92f,.65f),new(.67f,.42f,1),Amber,Rose,Blue,Rose,new(.76f,.48f,.94f),Amber};

        // Use the two ends of a seeded interval, so adjacent rows share an alley
        // without storing or regenerating the entire street behind the camera.
        float RowStart(int i,float span)=>i*span+Pick(i,101)*span*.29f;
        void Market(float distance,float time,bool station,RegionSettings settings)
        {
            for(float x=160-Mathf.Repeat(distance,320);x<RightEdge+160;x+=320)
                Art("Pavement",x,200,320,32,Color.white,1);
            float span=station?346:401;
            int first=Mathf.FloorToInt(distance/span)-2;
            for(int i=first;i*span-distance<RightEdge+span;i++)
            {
                float start=RowStart(i,span)-distance;
                float end=RowStart(i+1,span)-distance;
                if(end< -60)continue;
                int limit=Mathf.Clamp(settings.maxShops,2,5);
                float alley=settings.alleyWidth*(.58f+.62f*Pick(i,4));
                float cursor=start+4;
                int variant=(int)(Pick(i,55)*Shops.Length);
                int step=Pick(i,5)<.5f?3:7;
                float previous=0;
                for(int j=0;j<limit && cursor+80<=end-alley;j++)
                {
                    int kind=(variant+j*step)%Shops.Length;
                    float x=cursor+40;
                    float floor=194+Mathf.Floor(Pick(i,26+j)*5);
                    float roof=floor-55;
                    Color sign=Lamps[kind];
                    Art("Dot",x,floor,78,3,Ink,2);
                    if(j>0)
                    {
                        float length=x-previous;
                        for(int k=0;k<4;k++)
                        {
                            float bend=k==0||k==3?0:4;
                            Art("Dot",previous+length*(k+.5f)*.25f,126+bend,1+length*.26f,1,Ink,3,false,false,15-10*k);
                        }
                    }
                    previous=x;
                    Art(Shops[kind],x,floor-34,80,68,new Color(.89f,.83f,.95f),5);
                    Light(x,roof+10,59,sign,.25f);
                    for(int k=0;k<4;k++)
                        Art("Dot",x+Pick(i,j*10+k)*30-15,floor+2+k*3,9+Pick(i,k+82)*21,1,
                            new Color(sign.r,sign.g,sign.b,.26f-k*.05f),6);
                    if(kind==0 || kind==4)
                    {
                        float f=Mathf.Repeat(time*.42f+variant*.12f,1);
                        Art("Aura",x+11+4*Mathf.Sin(6*f),floor-23-f*14,8+8*f,9+10*f,
                            new Color(1,.8f,.77f,.31f*(1-f)),7);
                    }
                    if(Pick(i,j+48)<.51f)Group(i*13+j,x-18,202,32,1,false,true);
                    cursor+=80+Mathf.Floor(settings.shopGap*Pick(i,13+j));
                }
                float space=end-cursor;
                if(station)
                {
                    float col=end-14;
                    Art("Dot",col,96,12,194,Ink,5);
                    Art("Dot",col-3,93,3,186,Night,6);
                    Art("Dot",col,187,17,12,Ink,6);
                    Art("Dot",col,125,10,2,Blue,7);
                    Art("Dot",col,91,2,24,Amber,7);
                    Light(col,91,38,Amber,.3f);
                    if(space>130)
                    {
                        float bench=cursor+38;
                        Art("Dot",bench,189,49,12,Ink,5);
                        Art("Dot",bench,186,45,5,Night,6);
                        Art("Dot",bench,191,46,2,Blue,6);
                        for(int k=-1;k<=1;k++)Art("Dot",bench+k*15,186,1,6,Ink,7);
                    }
                }
                else if(space>98)
                {
                    float h=70+Mathf.Floor(Pick(i,21)*18);
                    Art("NR_Palms",end-53,197-h*.47f,h*1.35f,h,new Color(.62f,.65f,.8f),5,variant%2==0);
                    Art("Dot",end-53,198,66,2,Ink,6);
                }
                Group(i+81,end-space*.41f,207,32,1+(int)(Pick(i,19)*Mathf.Min(3,space/46)),false);
            }
        }

        void Group(int block,float x,float floor,float height,int count,bool front,bool warm=false)
        {
            int start=(int)(14*Pick(block,13));
            int stride=Pick(block,9)<.5f?3:5;
            for(int j=0;j<count;j++)
            {
                int index=(start+j*stride)%Passengers.Length;
                float h=Mathf.Round(height*(.96f+.09f*Pick(block,21+j)));
                float at=x+(j-(count-1)*.5f)*height*.44f+Pick(block,130+j)*3;
                bool facing=Pick(block,40+j)>.5f;
                float value=.84f+Pick(block,64+j)*.15f;
                float opacity=front?.45f*Mathf.SmoothStep(.22f,1,Mathf.Abs(at-Road.HeroPixel)/70):1;
                Color tint=front?new Color(.25f,.24f,.39f,opacity):new Color(value*.93f,value,value+.09f);
                float w=Mathf.Round(h*.5f);
                if(!front)
                {
                    Art("Dot",at,floor,h*.41f,2,new Color(.035f,.023f,.09f,.82f),7);
                    if(warm)tint=new Color(1,.75f,.62f);
                }
                Art(Passengers[index],at,floor-h*.5f,w,h,tint,front?2:8+j,facing,front);
            }
        }

        void Traffic(float t)
        {
            for(int lane=0;lane<3;lane++)
            {
                float shift=t*(lane==1?-58:34+lane*24);
                for(int i=Mathf.FloorToInt(shift/369)-1;i*369-shift<RightEdge+55;i++)
                {
                    int k=lane*417+i;
                    float x=i*369-shift+Pick(k,9)*225,y=37+lane*27+Pick(k,8)*14;
                    float w=24+Pick(k,7)*17;
                    int dir=lane==1?-1:1;
                    Art("Car0",x,y,w,w*.39f,Night,2,dir<0);
                    Art("Dot",x+dir*w*.55f,y+2,9,1,SurfaceView.Rose,3);
                    Light(x-dir*w*.4f,y,21,Blue,.42f);
                }
            }
        }

        void Sky(float t,float speed)
        {
            // Keep the entire skyline open above the roof.
            for(int i=0;i<17;i++)
            {
                float width=RightEdge+130;
                float d=t*speed*(1.4f+Pick(i,23)*1.6f)+Pick(i,4)*width;
                int cycle=Mathf.FloorToInt(d/width);
                float x=width-Mathf.Repeat(d,width)-60;
                float y=17+Pick(cycle,i+53)*182;
                Art("Dot",x,y,9+Pick(cycle,i+42)*43,1,new Color(.59f,.83f,1,.08f+Pick(i,72)*.18f),3);
            }
            float distance=t*48;
            for(int i=Mathf.FloorToInt(distance/370)-1;i*370-distance<RightEdge;i++)
            {
                float x=i*370-distance+Pick(i,7)*190,y=41+Pick(i,14)*75;
                Art("Car0",x,y,14,5,Night,2);
                Art("Dot",x+10,y,9,1,Ice,3);
            }
        }
    }
}
