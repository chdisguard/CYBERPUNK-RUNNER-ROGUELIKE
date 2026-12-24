using UnityEngine;
using System.Collections.Generic;

namespace Neon.Surface
{
    internal static class SwingArt
    {
        public static readonly string[,] Keys=new string[3,5];
        public static void Build(Dictionary<string,Sprite> art)
        {
            for(int slash=0;slash<3;slash++)
            for(int frame=0;frame<5;frame++)
            {
                string key=Keys[slash,frame]=$"Sweep{slash}_{frame}";
                var tex=new Texture2D(80,80,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
                var pixels=new Color32[6400];
                for(int i=0;i<pixels.Length;i++)
                {
                    float x=i%80-39.5f,y=i/80-39.5f;
                    if(slash==2)y=(y-.18f*x)*1.85f;
                    float radius=Mathf.Sqrt(x*x+y*y);
                    float angle=Mathf.Atan2(y,x)*Mathf.Rad2Deg*(slash==1?-1:1);
                    float trail=Mathf.Repeat(angle-35+frame*51,360)/153;
                    float rim=(slash==2?38:33)-radius-5*trail;
                    if(trail>=1 || rim<0 || rim>15 || rim>10 && rim<13)continue;
                    var tint=slash==1?SurfaceView.Rose:SurfaceView.Ice;
                    var color=Color.Lerp(tint,Color.white,rim<2 || trail<.06f?1:0);
                    color.a=(1-trail)*(rim<3?1:rim>12?.58f:.64f-.05f*rim)*(frame==4?.4f:1);
                    pixels[i]=color;
                }
                tex.SetPixels32(pixels);tex.Apply(false,true);
                art[key]=Sprite.Create(tex,new Rect(0,0,80,80),Vector2.one*.5f,32);
            }
        }
    }
}
