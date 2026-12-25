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
        public enum Answer { Jump, Slide, Deflect, Pair, Precision, Terrain, Overhead, Chase, Volley, Pass, Swarm }

        [System.Serializable]
        public struct Role
        {
            public Answer action;
            public Kind first,alternate;
            public bool heavy;
            [Min(0)] public float weight;
            public Role(Answer action,Kind first,Kind alternate,bool heavy=false)
            {
                this.action=action;this.first=first;this.alternate=alternate;
                this.heavy=heavy;weight=1;
            }
        }

        [System.Serializable]
        public sealed class Direction
        {
            public Role[] roles={
                new(Answer.Jump,Kind.Bot,Kind.Ninja,true),
                new(Answer.Slide,Kind.Car,Kind.Truck,true),
                new(Answer.Deflect,Kind.Shell,Kind.Bot,true),
                new(Answer.Pair,Kind.Turret,Kind.Dart),
                new(Answer.Precision,Kind.Ninja,Kind.Turret),
                new(Answer.Terrain,Kind.Barrier,Kind.Barrier),
                new(Answer.Overhead,Kind.Laser,Kind.Laser),
                new(Answer.Chase,Kind.Cop,Kind.Cop,true),
                new(Answer.Volley,Kind.Gunner,Kind.Gunner),
                new(Answer.Pass,Kind.Bike,Kind.Bike),
                new(Answer.Swarm,Kind.Dart,Kind.Dart)
            };
            public Kind[] terrain={Kind.Barrier,Kind.Roof,Kind.PulseLaser,Kind.Gap,Kind.Pit};
            [Header("Phrase dynamics")]
            [Range(.05f,1)] public float dropThreshold=.24f;
            [Range(.01f,.75f)] public float releaseThreshold=.15f;
            [Range(.1f,2)] public float breathBeats=1;
            [Range(1,8)] public int peakBeats=4;
            [Range(0,1)] public float repeatBonusGate=.08f;
            [Range(0,.3f)] public float tieWindow=.055f;
            [Range(0,1)] public float restDrive=.12f;
            [Range(0,1)] public float offbeatThreshold=.12f;
            [Range(0,1)] public float swarmAccent=.38f;
            [Range(1,3)] public float swarmGap=1.5f;
            [Range(0,2)] public float runPriority=.26f;
            [Range(1,4)] public int swarmSpacingBars=2;
            [Range(.5f,3)] public float holdBeats=1.25f;
            [Range(0,1)] public float holdEnergy=.34f;
            [Range(0,1)] public float holdBias=.16f;
            [Range(0,1)] public float liftThreshold=.18f;
            [Range(.08f,.5f)] public float minimumReactionSeconds=.24f;
            [Header("Density")]
            public float bar=.26f,drive=.20f,tension=.14f,attack=.12f,energy=.10f,bass=.08f,accent=.10f;
            public float contrast=.7f,longContrast=.18f,rise=.12f,bassRise=.08f;
            public float intensityScale=.68f,basePressure=.62f,fastTempo=155,tempoRange=350;
            [Range(0,1)] public float introScale=.35f;
            [Min(1)] public int restGap=5,peakGap=1,trainingBars=8;
            [Header("Contact selection")]
            public float drum=.8f,color=.45f,stress=.3f,force=.2f,drop=.85f,lightDrop=.38f;
            public float variation=.15f,acceleration=.12f,transient=.12f;
            public float dark=.3f,bright=.45f,attackColor=.35f,valence=.2f,bassChange=.65f;
            [Range(0,1)] public float confidenceFloor=.55f;
            public float repetitionPenalty=.7f;
        }
        public RegionSettings regions=new();
        public Direction direction=new();
        public Mode light=new(2,20,.025f,0,2);
        public Mode pulse=new(0,0,0,.24f,3);
        public Mode overload=new(-2,-20,-.025f,.48f,3);
        public Mode Get(int level)=>level==0?light:level==1?pulse:overload;
    }
}
