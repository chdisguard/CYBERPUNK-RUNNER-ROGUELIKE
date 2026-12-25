using UnityEngine;

namespace Neon.Surface
{
    public enum Region { Surface, Underground, Tunnel, Carriage, Bridge }

    [System.Serializable]
    public sealed class RegionSettings
    {
        [Min(4)] public int barsPerStage=16;
        [Min(2)] public int stagesToBridge=3;
        [Min(1)] public int choiceBeats=4;
        [Range(1,4)] public float fadeBeats=2.5f;
        [Range(4,12)] public float trainExitBeats=8;
        [Range(2,6)] public float boardingBeats=4;
        public float surfaceSpeed=11,undergroundSpeed=36,tunnelSpeed=66,carriageSpeed=24,bridgeSpeed=18;
        [Range(1,1.3f)] public float stationZoom=1.12f,trainZoom=1.23f;
        [Range(0,1)] public float stationGround=.74f,tunnelGround=.45f,carriageSlide=.76f;
        [Range(30,75)] public float carriageRise=56;
        [Range(2,5)] public int maxShops=4;
        [Range(1,16)] public int shopGap=7;
        [Range(40,150)] public int alleyWidth=85;
        public float Speed(Region region)=>region switch
        {
            Region.Surface=>surfaceSpeed, Region.Underground=>undergroundSpeed,
            Region.Tunnel=>tunnelSpeed,Region.Carriage=>carriageSpeed,_=>bridgeSpeed
        };
        public float Zoom(Region region)=>region switch
        {
            Region.Underground=>stationZoom,Region.Carriage=>trainZoom,_=>1
        };
    }

    internal sealed class RegionRoute
    {
        public readonly RegionSettings Settings;
        readonly int length;
        int completed,choice;
        public Region Current {get;private set;}
        public Region Previous {get;private set;}
        public float Progress {get;private set;}=1;
        public float Blend=>Mathf.SmoothStep(0,1,Progress);
        public bool TrainExit=>Current==Region.Bridge && (Previous==Region.Carriage || Previous==Region.Tunnel);
        public bool PlatformDrop=>Previous==Region.Underground && Current==Region.Tunnel;
        public bool CatchTrain=>TrainExit && Previous==Region.Tunnel;
        public float Duration=>Previous==Current?0:TrainExit?Settings.trainExitBeats:
            Boarding || PlatformDrop?Settings.boardingBeats:Settings.fadeBeats;
        public float Phase(float from,float to)=>Mathf.Clamp01((Progress-from)/(to-from));
        public float Rise=>Mathf.SmoothStep(0,1,Phase(.21f,.54f));
        public float ExitLight=>Mathf.SmoothStep(0,1,Phase(.56f,.95f));
        public float Approach {get;private set;}
        public float StationDoor=>Mathf.Lerp(StageSpace.RightEdge+22,210,Approach);
        public float Zoom=>Mathf.Lerp(Settings.Zoom(Previous),Settings.Zoom(Current),Blend);
        public float CameraDrop=>Settings.carriageRise*Mathf.Lerp(Previous==Region.Carriage?1:0,Current==Region.Carriage?1:0,Blend);
        public bool Crossing=>Progress<1;
        public bool Stairs=>Current==Region.Underground || Previous==Region.Underground && Current==Region.Surface;
        public bool Boarding=>Current==Region.Carriage;
        public bool Descending=>Current==Region.Underground && Previous==Region.Surface ||
            Current==Region.Tunnel || Current==Region.Bridge && Previous==Region.Surface;
        // Include the approach to the edge and the run-out in the camera shot.
        public float Travel=>TrainExit?Phase(.15f,.52f):PlatformDrop?Phase(.32f,.71f):Boarding?Progress:Mathf.Clamp01((Progress-.29f)/.58f);
        public float Lift
        {
            get
            {
                float arc=4*Travel*(1-Travel);
                if(CatchTrain)return 80*(Mathf.SmoothStep(0,1,Travel)-Rise)+arc*58;
                if(TrainExit)return arc*10;
                if(PlatformDrop)return 24*arc;
                return arc*(Boarding?4:Stairs?12:42);
            }
        }
        public string Pose=>Boarding || Travel<=0 || Travel>=1 || Stairs && !Descending?"Run":
            Travel<.55f?"JumpRise":"JumpFall";
        public bool Choosing {get;private set;}
        public float Boundary=>Current==Region.Bridge?float.PositiveInfinity:(completed+1)*length;
        public float QuietAt=>Boundary-Mathf.Clamp(Settings.choiceBeats,1,length/3);
        public float PlayFrom=>completed*length+Duration;
        public bool Final=>completed+1>=Settings.stagesToBridge || Current==Region.Carriage;
        public bool Up=>Choosing && Current!=Region.Surface;
        public bool Down=>Choosing && (Final?Current==Region.Surface:Current!=Region.Tunnel);
        public int Choice=>choice;
        public RegionRoute(RegionSettings data,int meter)
        {
            Settings=data;length=Mathf.Max(12,data.barsPerStage*meter);
        }
        Region Branch()
        {
            if(Final)return Region.Bridge;
            return Current switch
            {
                Region.Surface=>choice<0?Region.Underground:Region.Surface,
                Region.Tunnel=>choice>0?Region.Underground:Region.Tunnel,
                Region.Underground=>choice>0?Region.Surface:choice<0?Region.Tunnel:Region.Carriage,
                _=>Region.Bridge
            };
        }

        public void Advance(float beat,bool up,bool down)
        {
            if(beat>=Boundary && Choosing && !Final && up!=down && (up?Up:Down))choice=up?1:-1;
            while(beat>=Boundary)
            {
                Previous=Current;
                Current=Branch();
                completed++;choice=0;
            }
            Choosing=beat>=QuietAt;
            Approach=Choosing?Mathf.SmoothStep(0,1,Mathf.InverseLerp(QuietAt,Boundary,beat)):0;
            if(Choosing && !Final && up!=down && (up?Up:Down))choice=up?1:-1;
            Progress=Previous==Current?1:Mathf.Clamp01((beat-completed*length)/Mathf.Max(1,Duration));
        }
    }
}
