using UnityEngine;

namespace Neon.Surface
{
    [CreateAssetMenu(menuName="Surface/Pacing")]
    public sealed class SurfacePacing : ScriptableObject
    {
        [System.Serializable]
        public struct Mode
        {
            public int lifeDelta,windowDeltaMs;
            public float slashDelta,load;
            [Min(1)] public int simultaneous;
            public Mode(int hp,int ms,float slash,float intensity,int count)
            {lifeDelta=hp;windowDeltaMs=ms;slashDelta=slash;load=intensity;simultaneous=count;}
        }
        public Mode light=new(2,20,.025f,0,2);
        public Mode pulse=new(0,0,0,.24f,3);
        public Mode overload=new(-2,-20,-.025f,.48f,3);
        public Mode Get(int level)=>level==0?light:level==1?pulse:overload;
    }
}
