using System;

namespace Neon.Rhythm
{
    public readonly struct Pulse
    {
        public readonly int Bar, Beat, Step;
        public readonly double Seconds, Bpm;

        public Pulse(int bar, int beat, int step, double seconds, double bpm)
        {
            Bar = bar;
            Beat = beat;
            Step = step;
            Seconds = seconds;
            Bpm = bpm;
        }
    }

    // One-based indices. Time stays in the source timeline, even after a slow frame.
    public sealed class BeatGrid
    {
        readonly int beats, steps;
        int bar = 1, beat = 1, step = 1;
        double next, bpm;
        readonly TrackTempo timeline;
        public double NextSeconds=>next;
        double? phase;
        public double TargetBpm { get; set; }
        public double Bpm => bpm;
        public event Action<Pulse> Tick;

        public BeatGrid(double first, double tempo, int beats, int steps, TrackTempo timeline=null)
        {
            if (!(tempo > 0) || beats < 1 || steps < 1)
                throw new ArgumentOutOfRangeException();
            this.timeline=timeline;
            next = timeline?.First ?? first;
            bpm = TargetBpm = tempo;
            this.beats = beats;
            this.steps = steps;
        }

        public void Follow(double tempo, double first)
        {
            TargetBpm = tempo;
            phase = first;
        }

        public void Advance(double time)
        {
            while (next <= time + 1e-8)
            {
                if(timeline!=null)
                {
                    int n=(bar-1)*beats+beat-1;
                    bpm=60/(timeline.Seconds(n+1)-timeline.Seconds(n));
                }
                else if (beat == 1 && step == 1 && TargetBpm > 0 && !double.IsInfinity(TargetBpm))
                {
                    bpm = TargetBpm;
                    // Correct drift over the coming bar without moving the current tick.
                    if (phase.HasValue)
                    {
                        double period = 60 / bpm;
                        double error = Math.IEEERemainder(phase.Value - next, period);
                        double correction = Math.Max(-0.04, Math.Min(0.04, error / (period * beats)));
                        bpm /= 1 + correction;
                        phase = null;
                    }
                }
                var pulse = new Pulse(bar, beat, step, next, bpm);
                next += 60 / bpm / steps;
                if (++step > steps)
                {
                    step = 1;
                    if (++beat > beats) { beat = 1; bar++; }
                }
                Tick?.Invoke(pulse);
            }
        }
    }
}
