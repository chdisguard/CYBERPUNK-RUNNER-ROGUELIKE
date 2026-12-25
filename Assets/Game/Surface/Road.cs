using UnityEngine;
using Neon.Rhythm;
using System;

namespace Neon.Surface
{
    // Integrate the existing piecewise-linear beat map over a centred window.
    // Its derivative is the mean tempo. At steady tempo distance equals beat.
    internal sealed class RoadMotion
    {
        readonly MusicMap map;
        readonly double radius;
        float origin,offset;
        public RoadMotion(MusicMap map,float seconds)
        {
            this.map=map;radius=seconds;
            offset=-(float)Mean(0);
        }

        double Mean(double beat)
        {
            double t=map.Seconds(beat),left=t-radius,right=t+radius;
            double first=map.Beat(left),last=map.Beat(right);
            double previous=first,sum=0;
            for(double i=Math.Floor(first)+1;i<last;i++)
            {
                double next=map.Seconds(i);
                sum+=(previous+i)*(next-left);
                previous=i;
                left=next;
            }
            return (sum+(previous+last)*(right-left))/(4*radius);
        }

        public float At(float beat)=>offset+(float)Mean(beat-origin);
        public float Tempo(float beat)
        {
            double t=map.Seconds(beat-origin);
            return (float)((map.Beat(t+radius)-map.Beat(t-radius))*30/radius);
        }
        public void Loop(float beat)
        {
            offset=At(beat)-(float)Mean(0);
            origin=beat;
        }
    }

    internal static class Road
    {
        public const float HeroPixel=102;
        public static float Speed(Balance b)=>Mathf.Max(80,b.roadPixelsPerBeat);
        public static float Width=>270f*Screen.width/Mathf.Max(1,Screen.height);
        public static int Lead(Balance b)=>Mathf.Max(2,Mathf.CeilToInt((Width+48-HeroPixel)/Speed(b)+.5f));
        public static float Distance(float from,float to,Balance b)=>
            (b.motion==null?to-from:b.motion.At(to)-b.motion.At(from))*Speed(b);
        public static float Position(float now,float contact,Balance b)=>HeroPixel+Distance(now,contact,b);

        // Inverse of the horizontal projection used by the actor simulation.
        public static float ActorX(float pixel)
        {
            float dx=pixel-HeroPixel;
            return Runner.X+(dx<=40?dx:40+(dx-40)/1.68f);
        }
        public static float Pixel(float x)=>StageSpace.ScreenPoint(new Vector2(x,Runner.Floor)).x;
        public static float HoleEnd(Kind type)=>type==Kind.Gap?50:170;
    }
}
