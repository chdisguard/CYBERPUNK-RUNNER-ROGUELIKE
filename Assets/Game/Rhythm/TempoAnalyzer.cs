using System;

namespace Neon.Rhythm
{
    // Rolling onset envelope. No dependency on playback or frame rate.
    public sealed class TempoAnalyzer
    {
        readonly double[] onset;
        readonly double hop;
        int count;
        double previous, slow, fast;
        public double Bpm { get; private set; }
        public int Samples=>count;
        public double Phase { get; private set; }
        public double Confidence { get; private set; }
        public double Intensity => fast;
        public double Contrast => fast / Math.Max(0.001, slow);

        public TempoAnalyzer(double hopSeconds, double windowSeconds)
        {
            hop = hopSeconds;
            onset = new double[(int)Math.Ceiling(windowSeconds / hop)];
        }

        public void Push(double rms)
        {
            onset[count++ % onset.Length] = Math.Max(0, rms - previous);
            previous = rms;
            fast += (rms - fast) * (1 - Math.Exp(-hop / 0.25));
            slow += (rms - slow) * (1 - Math.Exp(-hop / 3));
        }

        double Back(int i) => onset[(count - 1 - i) % onset.Length];

        public void Estimate(double minimum, double maximum, double preferred)
        {
            int length = Math.Min(count, onset.Length);
            double best = 0;
            int period = 0;
            Confidence = 0;
            int lo = Math.Max(2, (int)Math.Round(60 / maximum / hop));
            int hi = Math.Min(length / 3, (int)Math.Round(60 / minimum / hop));
            for (int lag = lo; lag <= hi; lag++)
            {
                double xy = 0, xx = 0, yy = 0;
                for (int i = 0; i + lag < length; i++)
                {
                    double x = Back(i), y = Back(i + lag);
                    xy += x * y;
                    xx += x * x;
                    yy += y * y;
                }
                double correlation = xy / Math.Sqrt(xx * yy + 1e-14);
                double score = correlation / (1 + 0.12 * Math.Abs(Math.Log(lag * hop * preferred / 60)));
                if (score <= best) continue;
                best = score;
                Confidence = correlation;
                period = lag;
            }
            if (period == 0) return;

            // Fit a line through local peaks to recover fractional periods.
            double strongest = 0;
            int offset = 0;
            for (int j = 0; j < period; j++)
            {
                double sum = 0;
                for (int i = j; i < length; i += period) sum += Back(i);
                if (sum > strongest) { strongest = sum; offset = j; }
            }
            double w = 0, x1 = 0, y1 = 0, xx1 = 0, xy1 = 0;
            int radius = Math.Max(1, period / 10);
            for (int j = offset, k = 0; j < length; j += period, k++)
            {
                int peak = j;
                for (int i = Math.Max(0, j-radius); i <= j+radius && i < length; i++)
                    if (Back(i) > Back(peak)) peak = i;
                double weight = Back(peak);
                w += weight;
                x1 += weight * k;
                y1 += weight * peak;
                xx1 += weight * k * k;
                xy1 += weight * k * peak;
            }
            double det = w * xx1 - x1 * x1;
            double fitted = det > 1e-10 ? (w * xy1 - x1 * y1) / det : period;
            if (Math.Abs(fitted - period) > radius) fitted = period;
            double interval = fitted * hop;
            Bpm = Math.Min(maximum, Math.Max(minimum, 60 / interval));
            double anchor = (count - 1 - (y1 - fitted * x1) / w) * hop;
            Phase = anchor - Math.Floor(anchor / interval) * interval;
            if (interval - Phase < hop) Phase = 0;
        }
    }
}
