using System;

namespace Neon.Rhythm
{
    public enum MusicWindow { QuarterBeat, Beat, Bar, FourBars, SixteenBars }

    public readonly struct Dynamics
    {
        public readonly Atmosphere Velocity, Acceleration;
        public readonly float Variation, DriveIntegral;
        public readonly double Elapsed;

        internal Dynamics(Atmosphere velocity, Atmosphere acceleration, float variation,
            float integral, double elapsed)
        {
            Velocity = velocity;
            Acceleration = acceleration;
            Variation = variation;
            DriveIntegral = integral;
            Elapsed = elapsed;
        }
    }

    public sealed partial class MusicMap
    {
        readonly double beatSeconds, barSeconds;
        readonly double[] driveArea;
        readonly Atmosphere weights;

        public double WindowSeconds(MusicWindow scale) => scale switch
        {
            MusicWindow.QuarterBeat => beatSeconds / 4,
            MusicWindow.Beat => beatSeconds,
            MusicWindow.Bar => barSeconds,
            MusicWindow.FourBars => barSeconds * 4,
            MusicWindow.SixteenBars => barSeconds * 16,
            _ => throw new ArgumentOutOfRangeException(nameof(scale))
        };

        // Exact integral of the linear interpolation, including fractional edge samples.
        double Area(double t)
        {
            int i = Math.Min((int)(t/hop),curve.Length-1);
            return driveArea[i] + (t-i*hop)*(curve[i].Drive+Evaluate(t).Drive)*.5;
        }

        static Atmosphere Slope(Atmosphere a, Atmosphere b, float dt) => new Atmosphere {
            Drive = (b.Drive-a.Drive)/dt, Energy = (b.Energy-a.Energy)/dt,
            Attack = (b.Attack-a.Attack)/dt, Bass = (b.Bass-a.Bass)/dt,
            Brightness = (b.Brightness-a.Brightness)/dt, Tension = (b.Tension-a.Tension)/dt,
            Valence = (b.Valence-a.Valence)/dt
        };

        public Dynamics DynamicsAt(double seconds, MusicWindow scale)
        {
            double end = Math.Max(0, Math.Min(seconds,Duration));
            double width = Math.Min(end,WindowSeconds(scale));
            if(timeline!=null)
            {
                double span=WindowSeconds(scale)/beatSeconds;
                width=Math.Min(end,end-Seconds(Beat(end)-span));
            }
            if (width <= 0) return default;
            double start = end-width;
            var a = Evaluate(start);
            var b = Evaluate(end);
            var mid = Evaluate(start+width*.5);
            float half = (float)(width*.5);
            var v = width < .00001 ? default : Slope(a,b,(float)width);
            var acceleration = width < hop ? default :
                Slope(Slope(a,mid,half),Slope(mid,b,half),half);
            float variation = Math.Abs(v.Drive*weights.Drive) + Math.Abs(v.Energy*weights.Energy)
                + Math.Abs(v.Attack*weights.Attack) + Math.Abs(v.Bass*weights.Bass)
                + Math.Abs(v.Brightness*weights.Brightness) + Math.Abs(v.Tension*weights.Tension)
                + Math.Abs(v.Valence*weights.Valence);
            return new Dynamics(v,acceleration,variation,(float)(Area(end)-Area(start)),width);
        }
    }
}
