using System;
using UnityEngine;

namespace Neon.Rhythm
{
    public sealed class RhythmEvents : MonoBehaviour
    {
        public event Action<Pulse> BarStarted, BeatStarted, StepStarted;
        public event Action<double, bool> EnergyChangePreview;
        public event Action<Phrase> PhraseStarted, PatternRepeated;
        public event Action<MusicMap> MapReady;
        public event Action<MusicWindow, Dynamics> DynamicsChanged;
        public event Action<Atmosphere> MoodChanged;
        public event Action<IntroCue> LongIntro;
        public event Action ResetTimeline;
        public MusicMap Map { get; private set; }
        public Atmosphere Mood { get; private set; }
        public Phrase CurrentPhrase { get; private set; }
        public Phrase NextPhrase { get; private set; }
        int index;

        // The planner can read the same markers before the live preview fires.
        System.Collections.Generic.IReadOnlyList<(double time,bool rising)> shifts;
        public int EnergyShift(double from,double until)
        {
            if(shifts==null)return 0;
            int lo=0,hi=shifts.Count;
            while(lo<hi)
            {
                int mid=(lo+hi)/2;
                if(shifts[mid].time<from)lo=mid+1;else hi=mid;
            }
            if(lo==shifts.Count || shifts[lo].time>=until)return 0;
            return shifts[lo].rising?1:-1;
        }

        internal void Install(MusicMap map,TempoStream stream=null)
        {
            shifts=stream?.Changes;
            Map = map;
            MapReady?.Invoke(map);
        }

        internal void Suggest(IntroCue cue) { Intro=cue; LongIntro?.Invoke(cue); }

        internal void Sample(double time)
        {
            if (Map == null) return;
            Mood = Map.Evaluate(time);
            Map.Locate(time,out var current,out var next);
            CurrentPhrase = current;
            NextPhrase = next;
            MoodChanged?.Invoke(Mood);
            if (DynamicsChanged != null)
                for (var scale = MusicWindow.QuarterBeat; scale <= MusicWindow.SixteenBars; scale++)
                    DynamicsChanged?.Invoke(scale, Map.DynamicsAt(time,scale));
            while (index < Map.Phrases.Count && Map.Phrases[index].Start <= time)
            {
                var phrase = Map.Phrases[index++];
                PhraseStarted?.Invoke(phrase);
                if (phrase.Occurrence > 1) PatternRepeated?.Invoke(phrase);
            }
        }

        public IntroCue Intro {get;private set;}
        public Pulse Current { get; private set; }

        internal void Rewind()
        {
            Current = default;
            index = 0;
        }

        internal void ResetTrack()
        {
            Current = default;
            Mood = default;
            CurrentPhrase = NextPhrase = default;
            Intro=default;
            shifts=null;
            Map = null;
            index = 0;
            ResetTimeline?.Invoke();
        }

        internal void Preview(double seconds, bool rising) =>
            EnergyChangePreview?.Invoke(seconds, rising);

        internal void Receive(Pulse pulse)
        {
            Current = pulse;
            if (pulse.Step == 1)
            {
                if (pulse.Beat == 1) BarStarted?.Invoke(pulse);
                BeatStarted?.Invoke(pulse);
            }
            StepStarted?.Invoke(pulse);
        }
    }
}
