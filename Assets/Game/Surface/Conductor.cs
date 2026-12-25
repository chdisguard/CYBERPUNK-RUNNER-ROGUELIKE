using System.Collections.Generic;
using UnityEngine;
using Answer=Neon.Surface.SurfacePacing.Answer;

namespace Neon.Surface
{
    // One score per phrase. Dates in the queue are track beats, including fractions.
    public sealed class Conductor
    {
        sealed class Phrase
        {
            public readonly List<(float start,Pattern a,Pattern b)> cast=new();
            public readonly List<Decision> steps=new();
            public int visits;
            public float load;
        }

        readonly Dictionary<(Region,int,int),Phrase> phrases=new();
        Region area;
        RegionSettings regions;
        float firstSpawn;
        readonly List<(float start,Pattern plan)> queue=new();
        readonly List<Decision> cues=new();
        readonly System.Random random;
        readonly Balance rules;
        readonly int meter;
        readonly SurfacePacing.Direction weights;
        readonly ActionPlanner planner;
        readonly int simultaneous;
        int next;
        float lastBonus=-100;
        float previewBeat=-100;
        bool rising;
        float Range(Vector2 limits)=>Mathf.Lerp(limits.x,limits.y,(float)random.NextDouble());

        public Conductor(Balance rules,int beatsPerBar,SurfacePacing.Mode difficulty,int seed,SurfacePacing.Direction direction=null)
        {
            this.rules=rules;meter=Mathf.Max(1,beatsPerBar);
            weights=direction??new SurfacePacing.Direction();
            random=new System.Random(seed);
            planner=new ActionPlanner(rules,meter,weights,difficulty);
            simultaneous=difficulty.simultaneous;
        }

        public void Loop()
        {
            next=0;queue.Clear();cues.Clear();lastBonus=previewBeat=-100;
        }

        internal bool OnCue(float beat,float window,bool up,bool down,bool cut,bool fire)
        {
            for(int i=cues.Count-1;i>=0;i--)
            {
                var cue=cues[i];
                if(cue.At<beat-window){cues.RemoveAt(i);continue;}
                if(cue.At>beat+window)continue;
                if(cue.Input switch
                {
                    InputBeat.Jump=>up,InputBeat.Slide=>down,InputBeat.Sword=>cut,_=>fire
                })return true;
            }
            return false;
        }

        public void Preview(float beat,bool up)
        {
            previewBeat=beat;rising=up;
            if(!up)queue.RemoveAll(item=>item.plan.Bonus && item.start>=beat-1);
        }

        public void Prepare(float beat,SurfaceScore music,float level,float tempo)
            =>Prepare(beat,music,level,tempo,null,0);

        internal void Prepare(float beat,SurfaceScore music,float level,float tempo,RegionRoute route,float carry)
        {
            area=route?.Current??Region.Surface;
            regions=route?.Settings;
            firstSpawn=route==null?0:Mathf.Max(0,route.PlayFrom-carry);
            int until=music.End;
            if(route!=null)
            {
                if(route.Choosing || route.Crossing)
                {
                    queue.Clear();cues.Clear();rising=false;
                    return;
                }
                if(!float.IsInfinity(route.QuietAt))
                    until=Mathf.Min(until,Mathf.FloorToInt(route.QuietAt-carry));
                next=Mathf.Max(next,Mathf.CeilToInt(firstSpawn));
            }
            int horizon=Mathf.Max(meter*2+1,meter+rules.swarm+3,AirUnits.CarLead(rules),
                rules.shellLeadBeats,Road.Lead(rules));
            while(next<until && next<=beat+horizon)
            {
                int length=Mathf.Min(until-next,music.Segment(next,out int key));
                int ticks=length*music.Division;
                float sum=0;
                var points=new List<Accent>(ticks);
                for(int i=0;i<ticks;i++)
                {
                    var point=music.Sample(next+(float)i/music.Division,level,tempo);
                    sum+=point.Load;
                    points.Add(point);
                }
                Schedule(next,key,length,music.Division,points,sum/ticks);
                next+=length;
            }
        }

        internal void Schedule(int origin,int id,int length,int division,List<Accent> points,float load)
        {
            if(!phrases.TryGetValue((area,id,length),out var phrase))
            {
                phrase=new Phrase{load=load};
                var lines=planner.Write(points,origin,length,division,area,regions,firstSpawn);
                Cast(lines,phrase,origin);
                phrases.Add((area,id,length),phrase);
            }
            foreach(var step in phrase.steps)
                cues.Add(new Decision(origin+step.At,step.Input));
            bool alternate=(phrase.visits&1)!=0;
            foreach(var slot in phrase.cast)
            {
                var plan=alternate?slot.b:slot.a;
                // Start assembling on a whole pulse, even for a syncopated contact.
                float spawn=origin+slot.start;
                if(spawn>=firstSpawn)queue.Add((plan.Main==Kind.Dart?Mathf.Floor(spawn):spawn,plan));
            }
            if(phrase.visits++>0 && load>phrase.load+weights.repeatBonusGate)
            {
                // Add an optional, non-attacking target only in a gap in the core.
                foreach(var point in points)
                {
                    if(point.Stage==Passage.Rest || point.Beat<origin+2 || point.Beat>origin+length-2)continue;
                    float local=point.Beat-origin;
                    if(phrase.cast.Exists(x=>Mathf.Abs(x.start+x.a.Contact-local)<1.5f))continue;
                    Bonus(point.Beat);
                    break;
                }
            }
            queue.Sort((a,b)=>a.start.CompareTo(b.start));
        }

        void Bonus(float beat)
        {
            if(area==Region.Carriage || beat-2<firstSpawn || beat-lastBonus<Mathf.Max(2*meter,rules.bonusOrbitBeats+3))return;
            lastBonus=beat;
            queue.Add((beat-2,new Pattern(Kind.Dart,meter,rules,Range(rules.dartRange),62,2,1,true)));
        }

        public bool Take(float beat,List<Encounter> live,out float start,out Pattern plan)
        {
            if(rising && previewBeat>=beat+2 && previewBeat-beat<=3)
            {
                rising=false;
                Bonus(previewBeat);
                queue.Sort((a,b)=>a.start.CompareTo(b.start));
            }
            while(queue.Count>0 && queue[0].start<=beat+.0001f)
            {
                (start,plan)=queue[0];
                queue.RemoveAt(0);
                if(plan.Bonus)
                {
                    int active=0;
                    bool occupied=false;
                    foreach(var wave in live)
                    {
                        if(!wave.Idle)active++;
                        if(wave.Plan.Main<=Kind.Laser || wave.Plan.Main==Kind.Turret && wave.Plan.FormationSize>wave.Plan.Count)occupied=true;
                    }
                    if(occupied || active>=simultaneous)continue;
                }
                return true;
            }
            start=0;plan=default;return false;
        }

        void Cast(List<ActionLine> lines,Phrase phrase,int origin)
        {
            // Budget fixed performers across the phrase, regardless of contact order.
            int enemies=0,unchanged=0,reserved=lines.FindAll(x=>x.Extended).Count;
            lines.Sort((a,b)=>a.Extended==b.Extended?a.Contact.CompareTo(b.Contact):a.Extended.CompareTo(b.Extended));
            int remaining=lines.Count-reserved;
            
            foreach(var line in lines)
            {
                if(!line.Extended)remaining--;
                var action=line.Action;
                // A short phrase cannot afford an unchanged group. Keep the
                // opening pair with an interchangeable turret on the reprise.
                if(action==Answer.Swarm && line.Offsets!=null && (unchanged+1)*5>enemies+1)
                {
                    action=Answer.Pair;
                    line.Offsets=new[]{0f,line.Offsets[1]};
                    line.Steps.RemoveRange(2,line.Steps.Count-2);
                }
                float top=float.NegativeInfinity;
                var options=new List<(SurfacePacing.Role role,float score)>();
                foreach(var role in weights.roles)
                {
                    if(role.weight<=0)continue;
                    bool terrain=role.action==Answer.Terrain;
                    bool street=area==Region.Surface;
                    if(!street && (role.first==Kind.Car || role.alternate==Kind.Car))continue;
                    if(area==Region.Carriage && !terrain && action!=Answer.Precision)continue;
                    if(terrain)
                    {
                        if(action!=Answer.Slide && enemies+remaining<4*reserved)continue;
                        if(action!=Answer.Jump && action!=Answer.Slide || Road.Lead(rules)>origin+line.Contact-firstSpawn)continue;
                    }
                    else if(role.action!=action || role.first>=Kind.Bolt || role.alternate>=Kind.Bolt)continue;
                    if(!terrain && role.first==role.alternate && (unchanged+1)*5>enemies+1)continue;
                    float fit=Mathf.Log(role.weight)+(line.Heavy==role.heavy?weights.tieWindow:0);
                    if(role.first==Kind.Car || role.alternate==Kind.Car)fit+=line.Hold*weights.holdBias;
                    if(terrain && area==Region.Underground && action==Answer.Jump)fit-=regions.stationGround;
                    if(terrain && line.Climax)fit-=weights.repetitionPenalty;
                    top=Mathf.Max(top,fit);
                    options.Add((role,fit));
                }
                if(options.Count==0)continue;
                options.RemoveAll(x=>x.score<top-weights.tieWindow);
                var chosen=options[random.Next(options.Count)].role;
                Kind a=chosen.first,b=chosen.alternate;
                int lead=line.Offsets==null?line.Lead:Pattern.FormationSlot(line.Offsets,line.Offsets.Length-1)+2;
                if(chosen.action==Answer.Terrain)
                {
                    var valid=new List<Kind>();
                    foreach(var kind in weights.terrain)
                        if(kind==Kind.PulseLaser || (action==Answer.Slide?kind==Kind.Roof:
                           kind==Kind.Barrier || kind==Kind.Gap || kind==Kind.Pit))valid.Add(kind);
                    if(valid.Count==0)continue;
                    a=b=area==Region.Carriage?Kind.Roof:valid[random.Next(valid.Count)];
                    lead=a==Kind.PulseLaser?Mathf.CeilToInt(rules.pulseCharge):Road.Lead(rules);
                }
                else
                {
                    enemies++;
                    if(a==b)unchanged++;
                    bool preferCar=line.Hold*weights.holdBias>weights.tieWindow && (a==Kind.Car || b==Kind.Car);
                    if(preferCar?b==Kind.Car:line.Offsets!=null?b==Kind.Dart:random.Next(2)==0)
                        (a,b)=(b,a);
                }
                float[] offsets=line.Offsets;
                int count=offsets?.Length??(action==Answer.Pair?2:rules.swarm);
                float x=Range(a==Kind.Shell || b==Kind.Shell?rules.shellRange:
                    a==Kind.Gunner?rules.gunnerRange:rules.dartRange);
                float y=Range(rules.flightHeight);
                phrase.steps.AddRange(line.Steps);
                phrase.cast.Add((line.Contact-lead,new Pattern(a,meter,rules,x,y,lead,count,offsets:offsets,phase:line.Contact%1),
                    new Pattern(b,meter,rules,x,y,lead,count,offsets:offsets,phase:line.Contact%1)));
            }
        }
    }
}
