using System.Collections.Generic;
using UnityEngine;
using Answer=Neon.Surface.SurfacePacing.Answer;

namespace Neon.Surface
{
    internal enum InputBeat { Jump,Slide,Sword,Reload,Shot }
    internal readonly struct Decision
    {
        public readonly float At,Until;
        public readonly InputBeat Input;
        public Decision(float at,InputBeat input,float hold=0){At=at;Until=at+hold;Input=input;}
    }

    // Times are relative to the phrase. No actors or prefab references in a score.
    internal sealed class ActionLine
    {
        public Answer Action;
        public float Contact,Load,MinimumGap,Hold;
        public int Lead;
        public float[] Offsets;
        public bool Heavy,Climax,Extended;
        public readonly List<Decision> Steps=new();
        public float End=>Mathf.Max(Contact+(Action==Answer.Jump?1.25f:0),Steps[Steps.Count-1].Until);
        public float Start=>Contact-Lead;
    }

    internal sealed class ActionPlanner
    {
        readonly Balance rules;
        readonly SurfacePacing.Direction w;
        readonly SurfacePacing.Mode mode;
        readonly int meter;
        public ActionPlanner(Balance b,int meter,SurfacePacing.Direction weights,SurfacePacing.Mode mode)
        {rules=b;this.meter=meter;w=weights;this.mode=mode;}

        public List<ActionLine> Write(List<Accent> points,int start,int length,int division,Region area=Region.Surface,RegionSettings regions=null,float firstSpawn=0)
        {
            var result=new List<ActionLine>();
            var drops=new List<float>();
            var rests=new List<float>();
            foreach(var p in points)
            {
                if(p.Stage==Passage.Drop && (drops.Count==0 || p.Beat-drops[drops.Count-1]>=1))drops.Add(p.Beat);
                if(p.Stage==Passage.Rest)rests.Add(p.Beat);
            }
            // Preserve chronological samples before sorting candidate starts by priority.
            var timeline=points.ToArray();
            // Prefer a held movement when energy persists without new sharp attacks.
            float Hold(Accent first)
            {
                if(first.Energy<w.holdEnergy || first.Stage==Passage.Drop)return 0;
                int index=Mathf.RoundToInt((first.Beat-start)*division);
                int end=index+Mathf.Max(1,Mathf.CeilToInt(w.holdBeats*division));
                if(end>=timeline.Length)return 0;
                float floor=first.Energy,peak=first.Energy,attack=0;
                for(int i=index+1;i<=end;i++)
                {
                    var next=timeline[i];
                    if(next.Stage==Passage.Rest || next.Stage==Passage.Drop)return 0;
                    floor=Mathf.Min(floor,next.Energy);
                    peak=Mathf.Max(peak,next.Energy);
                    attack+=Mathf.Max(next.Strike,next.Attack);
                }
                return floor<w.holdEnergy?0:Mathf.Clamp01(floor/Mathf.Max(.01f,peak)*(1-attack/(end-index)));
            }

            float[] Run(Accent first,int limit)
            {
                if(first.Strike<w.swarmAccent)return null;
                int index=Mathf.RoundToInt((first.Beat-start)*division);
                if(index>0 && timeline[index-1].Strike>first.Strike)return null;
                var offsets=new List<float>{0};
                float previous=first.Beat;
                bool skipped=false,quiet=false;
                for(int i=index+1;i<timeline.Length && offsets.Count<limit;i++)
                {
                    var hit=timeline[i];
                    float gap=hit.Beat-previous;
                    if(hit.Stage==Passage.Drop || gap>Mathf.Max(2,w.swarmGap))break;
                    if(hit.Stage==Passage.Rest){quiet=true;continue;}
                    bool hole=Pattern.SkipsBeat(gap);
                    if(hole)
                    {
                        if(skipped || timeline[i-division].Strike>=w.swarmAccent)break;
                    }
                    else if(gap>w.swarmGap || quiet)continue;
                    if(gap<Mathf.Max(rules.swordInterval,rules.slashBeats,w.minimumReactionSeconds*hit.Tempo/60))continue;
                    if(hit.Strike<w.swarmAccent || hit.Strike<timeline[i-1].Strike ||
                        i+1<timeline.Length && hit.Strike<timeline[i+1].Strike)continue;
                    offsets.Add(hit.Beat-first.Beat);
                    skipped|=hole;
                    quiet=false;
                    previous=hit.Beat;
                }
                return offsets.Count>1?offsets.ToArray():null;
            }
            // Rank accents before choosing a response. Avoid filling a quiet slot
            // simply because the previous enemy was destroyed early.
            // Prefer the beginning of a playable run over its loudest middle hit.
            var runs=new Dictionary<float,float[]>();
            var holds=new Dictionary<float,float>();
            foreach(var sample in timeline)
            {
                if(sample.Stage==Passage.Rest || sample.Beat<start+1 && start==0)continue;
                holds[sample.Beat]=Hold(sample);
                var chain=Run(sample,rules.swarm);
                if(chain!=null)runs[sample.Beat]=chain;
            }
            float Priority(Accent sample)=>sample.Rank+
                (holds.TryGetValue(sample.Beat,out float sustain)?sustain*w.holdBias:0)+
                (sample.Beat%1==0 && runs.ContainsKey(sample.Beat)?w.runPriority:0)+
                (runs.TryGetValue(sample.Beat,out var hits)?w.runPriority*(hits.Length-1):0);
            points.Sort((a,b)=>
            {
                int rank=Priority(b).CompareTo(Priority(a));
                return rank!=0?rank:a.Beat.CompareTo(b.Beat);
            });
            foreach(var p in points)
            {
                if(p.Stage==Passage.Rest || drops.Exists(x=>x>p.Beat && x-p.Beat<=w.breathBeats))continue;
                bool drop=drops.Contains(p.Beat);
                bool peak=drop || p.Stage==Passage.Peak || drops.Exists(x=>x<p.Beat && p.Beat-x<=w.peakBeats);
                float load=Mathf.Clamp01(w.intensityScale*p.Load+mode.load+rules.pressure-w.basePressure-
                    Mathf.Max(0,p.Tempo-w.fastTempo)/Mathf.Max(1,w.tempoRange)+
                    (peak?.28f:p.Stage==Passage.Build?.13f:0));
                if(!drop && p.Beat%1!=0 && p.Rank<w.offbeatThreshold)continue;
                float at=p.Beat-start;
                float gap=Mathf.Max(w.minimumReactionSeconds*p.Tempo/60,
                    Mathf.Round(Mathf.Lerp(w.restGap,w.peakGap,load)*division)/division);
                if(result.Exists(x=>Mathf.Abs(x.Contact-at)<Mathf.Min(gap,x.MinimumGap)))continue;

                bool heavy=drop || p.Heavy>p.Light;
                runs.TryGetValue(p.Beat,out var run);
                holds.TryGetValue(p.Beat,out float hold);
                bool spaced=!result.Exists(x=>(x.Action==Answer.Pair || x.Action==Answer.Swarm) &&
                    Mathf.Abs(x.Contact-at)<meter*w.swarmSpacingBars);
                if(!spaced)run=null;
                bool longForm=result.Count%5==4;
                bool extendedRun=run!=null && run.Length>2 &&
                    (longForm || result.Count==0 && start+at>=Pattern.FormationSlot(run,run.Length-1)+2);
                if(!extendedRun && run!=null && run.Length>2)run=new[]{0f,run[1]};
                int pulse=Mathf.RoundToInt(at*division);
                Answer choice;
                if(extendedRun)choice=Answer.Swarm;
                else if(run!=null && (!longForm || Pattern.SkipsBeat(run[1])))choice=Answer.Pair;
                else if(longForm)
                {
                    if(heavy)choice=load>.58f?Answer.Chase:Answer.Overhead;
                    else choice=peak?Answer.Volley:Answer.Pass;
                }
                else if(drop)choice=Answer.Slide;
                else if(hold>.5f && w.holdBias>0 && p.Light-p.Heavy<hold*w.holdBias)choice=Answer.Slide;
                else if(p.Lift>w.liftThreshold)choice=Answer.Jump;
                else if(p.Strike>w.swarmAccent && run==null)choice=Answer.Deflect;
                else if(heavy)choice=(pulse/division+result.Count)%2==0?Answer.Jump:Answer.Slide;
                else if(peak || p.Stage==Passage.Build)choice=Answer.Jump;
                else if(at%1==0 && result.Count%3==1)choice=Answer.Precision;
                else choice=Answer.Deflect;

                // Choose a playable response before casting a local enemy.
                // Distribute ground encounters deterministically through each phrase.
                bool carriage=area==Region.Carriage;
                bool interior=area!=Region.Surface;
                float mix=Mathf.Repeat(pulse*.618034f+result.Count*.37f,1);
                if(carriage)
                    choice=mix<regions.carriageSlide || at%1!=0?Answer.Slide:Answer.Precision;
                else if(area==Region.Underground || area==Region.Tunnel)
                {
                    float ground=area==Region.Underground?regions.stationGround:regions.tunnelGround;
                    if(mix<ground)choice=Answer.Jump;
                    else if(choice==Answer.Chase || choice==Answer.Pass)choice=Answer.Overhead;
                }
                else if(area==Region.Bridge && (choice==Answer.Pass || choice==Answer.Chase))choice=Answer.Jump;

                bool Accept(Answer action)
                {
                    var line=Arrange(action,at,action==Answer.Swarm || action==Answer.Pair?run:null);
                    if(interior && action==Answer.Slide)line.Lead=Road.Lead(rules);
                    line.Extended=action is Answer.Chase or Answer.Overhead or Answer.Swarm or Answer.Pass or Answer.Volley;
                    line.Hold=hold;line.Load=load;line.Heavy=heavy;line.Climax=drop;line.MinimumGap=gap;
                    if(start+line.Start<firstSpawn || line.End>=length || line.Steps[0].At<0)return false;
                    foreach(var step in line.Steps)
                    {
                        if(step.At>at && rests.Exists(x=>Mathf.Abs(x-start-step.At)<.5f))return false;
                        if(drops.Exists(x=>step.At+start<x && x-start-step.At<w.breathBeats && x!=p.Beat))return false;
                    }
                    if(!Playable.Fits(result,line,rules,mode.simultaneous))return false;
                    result.Add(line);
                    return true;
                }
                if(Accept(choice))continue;
                if(carriage)
                {
                    if(choice!=Answer.Slide)Accept(Answer.Slide);
                    continue;
                }
                if(extendedRun && choice==Answer.Swarm)
                {
                    run=new[]{0f,run[1]};
                    if(Accept(Answer.Pair))continue;
                }
                if(choice!=Answer.Deflect && Accept(Answer.Deflect))continue;
                if(choice!=Answer.Jump)Accept(Answer.Jump);
            }
            result.Sort((a,b)=>a.Contact.CompareTo(b.Contact));
            return result;
        }

        ActionLine Arrange(Answer action,float at,float[] offsets)
        {
            var line=new ActionLine{Contact=at,Action=action,Lead=4};
            void Add(InputBeat input,float offset=0,float duration=0)=>line.Steps.Add(new Decision(at+offset,input,duration));
            switch(action)
            {
                case Answer.Jump:
                    line.Lead=3;
                    Add(InputBeat.Jump,-.85f,1.4f);
                    break;
                case Answer.Slide:
                    line.Lead=AirUnits.CarLead(rules);
                    Add(InputBeat.Slide,-.25f,1.6f);
                    break;
                case Answer.Deflect:
                    line.Lead=rules.shellLeadBeats;
                    // Reserve the return of a surviving bot on the alternate pass.
                    for(int hp=3,offset=0;hp>0;hp-=Mathf.Max(1,rules.botSwordDamage),offset+=meter)
                        Add(InputBeat.Sword,offset);
                    break;
                case Answer.Precision:
                    Add(InputBeat.Reload,-3);
                    Add(InputBeat.Shot,-2);
                    break;
                case Answer.Overhead:
                    Add(InputBeat.Jump,-rules.apexBeats,rules.apexBeats);
                    Add(InputBeat.Sword);
                    break;
                case Answer.Chase:
                    line.Lead=3;
                    Add(InputBeat.Slide,-.25f,1);
                    Add(InputBeat.Jump,2.18f,1.3f);
                    Add(InputBeat.Slide,5.75f,1);
                    break;
                case Answer.Pass:
                    line.Lead=2;
                    Add(InputBeat.Jump,-.85f,1.3f);
                    for(int i=0;i<6;i++)Add(InputBeat.Sword,3+i+i/3);
                    break;
                case Answer.Volley:
                    line.Lead=2*meter+1;
                    for(int i=0;i<2*rules.bursts;i++)Add(InputBeat.Sword,i+i/2);
                    Add(InputBeat.Sword,rules.bursts*3);
                    break;
                case Answer.Pair:case Answer.Swarm:
                    line.Offsets=offsets;
                    int count=offsets?.Length??(action==Answer.Pair?2:rules.swarm);
                    line.Lead=Pattern.FormationSlot(offsets,count-1)+2;
                    for(int i=0;i<count;i++)Add(InputBeat.Sword,offsets==null?i:offsets[i]);
                    break;
            }
            return line;
        }
    }
}
