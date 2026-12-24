#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace Neon.Rhythm
{
    public static class MapChecks
    {
        static void CheckDynamics()
        {
            void Near(double actual, double expected)
            {
                if (double.IsNaN(actual) || Math.Abs(actual-expected) > .0001)
                    throw new Exception($"Dynamics: {actual} instead of {expected}");
            }
            // Linear, inverse and quadratic features, no smoothing at this precision.
            var input = new List<SoundFrame>();
            for (int i = 0; i <= 64; i++)
            {
                float x = i / 64f;
                input.Add(new SoundFrame { Energy = 1, Bass = x, Brightness = 1-x, Tension = x*x });
            }
            var weights = new Atmosphere { Bass = 2, Brightness = 1 };
            var map = new MusicMap(input,.125,8,0,1.5,3,1,4,.9f,.001f,0,0,1,0,weights);
            double[] lengths = {.125,.5,1.5,6,24};
            for (int i = 0; i < lengths.Length; i++)
            {
                var scale = (MusicWindow)i;
                Near(map.WindowSeconds(scale),lengths[i]);
                var sample = map.DynamicsAt(8,scale);
                double width = Math.Min(8,lengths[i]);
                Near(sample.Elapsed,width);
                Near(sample.Velocity.Bass,.125);
                Near(sample.Velocity.Brightness,-.125);
                Near(sample.Variation,.375);
                Near(sample.DriveIntegral,width-width*width/16);
                Near(sample.Acceleration.Bass,0);
                if (i > 0) Near(sample.Acceleration.Tension,1.0/32);
            }
            Near(map.DynamicsAt(0,MusicWindow.Bar).Variation,0);
            Near(map.DynamicsAt(.37,MusicWindow.Bar).DriveIntegral,.37*.37/16);
            Near(map.DynamicsAt(30,MusicWindow.SixteenBars).DriveIntegral,4);
        }

        public static void Run()
        {
            CheckDynamics();
            // Abstract feature vectors only. Identical energy, different spectral order.
            var frames = new List<SoundFrame>();
            foreach (int kind in new[] {0,1,0,1})
            for (int i = 0; i < 32; i++)
            {
                var frame = new SoundFrame { Energy = .25f, Attack = .2f, Bass = kind };
                frame.Lead[(i/4+kind*5)%12] = 1;
                frame.Chroma[0] = 1;
                frames.Add(frame);
            }
            MusicMap Build() => new MusicMap(frames,.0625,8,0,2,4,1,8,.82f,.25f,.4f,.3f,.2f,.1f);
            var map = Build();
            map.Locate(4.5,out var now,out var next);
            if (map.Phrases.Count != 4 || now.Id != 1 || now.Occurrence != 2 ||
                next.Id != 2 || next.Start != 6 || next.Occurrence != 2)
                throw new Exception("A-B-A-B segmentation");
            if (map.Evaluate(1).Drive >= map.Evaluate(3).Drive ||
                Math.Abs(map.Evaluate(2.00001).Drive-map.Evaluate(1.99999).Drive) > .001)
                throw new Exception("Continuous drive");
            foreach (var f in frames) { Array.Clear(f.Lead,0,12); f.Lead[2] = 1; }
            if (Build().Phrases.Count != 0) throw new Exception("Static spectrum");
            var fft = new SpectrumReader(44100);
            var silence = fft.Read(new float[fft.Size],0,1,fft.Size);
            if (silence.Attack != 0 || silence.Bass != 0 || silence.Energy != 0)
                throw new Exception("FFT silence");
        }
    }
}
#endif
