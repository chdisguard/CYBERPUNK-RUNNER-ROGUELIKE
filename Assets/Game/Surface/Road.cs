using UnityEngine;

namespace Neon.Surface
{
    internal static class Road
    {
        public const float HeroPixel=102;
        public static float Speed(Balance b)=>Mathf.Max(80,b.roadPixelsPerBeat);
        public static float Width=>270f*Screen.width/Mathf.Max(1,Screen.height);
        public static int Lead(Balance b)=>Mathf.Max(2,Mathf.CeilToInt((Width+48-HeroPixel)/Speed(b)+.5f));
        public static float Position(float until,Balance b)=>HeroPixel+until*Speed(b);

        // Inverse of the horizontal projection used by the actor simulation.
        public static float ActorX(float pixel)
        {
            float dx=pixel-HeroPixel;
            return Runner.X+(dx<=40?dx:40+(dx-40)/1.68f);
        }
        public static float Pixel(float x)=>SurfaceView.ScreenPoint(new Vector2(x,Runner.Floor)).x;
        public static float HoleEnd(Kind type)=>type==Kind.Gap?50:170;
    }
}
