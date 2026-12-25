using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Neon.Rhythm
{
    public sealed class WorldRhythm : MonoBehaviour
    {
        [Range(1,8)] public int minBars = 1;
        [Range(1,32)] public int maxBars = 8;
        [Range(.5f,1)] public float similarity = .82f;
        [Range(.03f,2)] public float smoothingSeconds = .28f;
        [Min(0)] public float loudnessWeight = .4f;
        [Min(0)] public float attackWeight = .3f;
        [Min(0)] public float lowEndWeight = .2f;
        [Min(0)] public float tensionWeight = .1f;
        [Range(4,32)] public int introBeats = 8;
        [Range(1.2f,5)] public float introRise = 2;
        [Range(1,3)] public float holdBeats = 3;
        public Atmosphere variationWeights = MusicMap.EqualWeights;
        public float Progress { get; private set; }

        public IEnumerator Prepare(AudioClip clip, double first, double bpm, int meter, RhythmEvents bus, TempoStream stream=null,bool automatic=true)
        {
            Progress = 0;
            int rate = clip.frequency, channels = clip.channels, length = clip.samples;
            // At least two sampling intervals inside the shortest derivative window.
            int hop = Math.Max(1,(int)(rate/Math.Max(16,8*bpm/60)));
            var reader = new SpectrumReader(rate);
            var frames = new List<SoundFrame>();
            // Unity reads only on the main thread. The worker owns each block until completion.
            int stride = hop*128;
            int capacity = Math.Min(length,stride+reader.Size);
            var pcm = new float[capacity*channels];
            for (int start = 0; start < length; start += stride)
            {
                int origin = Math.Min(start,length-capacity);
                if (!clip.GetData(pcm,origin)) yield break;
                int from = start-origin;
                int until = Math.Min(start+stride,length)-origin;
                var work = Task.Run(() =>
                {
                    stream?.Push(pcm,from,until,channels);
                    for (int i = from; i < until; i += hop)
                        frames.Add(reader.Read(pcm,i,channels,capacity));
                });
                while (!work.IsCompleted) yield return null;
                if (work.IsFaulted) { Debug.LogException(work.Exception); yield break; }
                Progress = .9f*(origin+until)/length;
            }
            var fit=stream?.Finish(first,bpm,meter,(double)length/rate,automatic);
            if(fit!=null)
            {
                first=fit.First;
                bpm=60/(fit.Seconds(1)-first);
            }
            int min = minBars, max = Math.Max(min,maxBars);
            float threshold = similarity, smooth = smoothingSeconds;
            float a = loudnessWeight, b = attackWeight, c = lowEndWeight, k = tensionWeight;
            var weights = variationWeights;
            var build = Task.Run(() => new MusicMap(frames,(double)hop/rate,(double)length/rate,
                first,60*meter/bpm,meter,min,max,threshold,smooth,a,b,c,k,weights,fit));
            while (!build.IsCompleted) yield return null;
            if (build.IsFaulted) { Debug.LogException(build.Exception); yield break; }
            Progress = 1;
            bus.Install(build.Result,stream);
            double beat = 60/bpm;
            var levels = new double[introBeats*4];
            for (int i = 0; i < levels.Length; i++)
            {
                int index = (int)((fit?.Seconds(i)??(first+beat*i))*rate/hop);
                if (index >= frames.Count) break;
                levels[i] = frames[index].Energy;
            }
            int intro = MusicContext.IntroLength(levels,introBeats,introRise);
            if (intro > 0) bus.Suggest(new IntroCue(first,fit?.Seconds(intro)??(first+intro*beat),holdBeats));
        }
    }
}
