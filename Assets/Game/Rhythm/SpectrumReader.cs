using System;

namespace Neon.Rhythm
{
    // Hann window, radix-2 FFT. Reuse scratch space across the entire track.
    internal sealed class SpectrumReader
    {
        readonly int size, rate;
        readonly double[] real, imag, window, cos, sin, last;
        readonly int[] reversal;

        public SpectrumReader(int sampleRate)
        {
            rate = sampleRate;
            size = 1024;
            while (size < rate * .085) size *= 2;
            real = new double[size];
            imag = new double[size];
            window = new double[size];
            cos = new double[size];
            sin = new double[size];
            last = new double[size];
            reversal = new int[size];
            for (int i = 0; i < size; i++)
            {
                double angle = 2 * Math.PI * i / size;
                cos[i] = Math.Cos(angle);
                sin[i] = -Math.Sin(angle);
                window[i] = .5 - .5 * cos[i];
                reversal[i] = (reversal[i >> 1] >> 1) | ((i & 1) * (size >> 1));
            }
        }

        public int Size => size;

        public SoundFrame Read(float[] pcm, int offset, int channels, int end)
        {
            double power = 0;
            for (int i = 0; i < size; i++)
            {
                int index = (offset + i) * channels;
                double value = 0;
                if (offset + i < end)
                    for (int c = 0; c < channels; c++) value += pcm[index+c];
                value /= channels;
                power += value * value;
                real[reversal[i]] = value * window[i];
                imag[i] = 0;
            }
            for (int span = 2; span <= size; span *= 2)
            {
                int half = span / 2;
                for (int start = 0; start < size; start += span)
                for (int i = start; i < start + half; i++)
                {
                    int j = i + half, k = (i-start) * (size/span);
                    double a = real[j]*cos[k] - imag[j]*sin[k];
                    double b = real[j]*sin[k] + imag[j]*cos[k];
                    real[j] = real[i]-a;
                    imag[j] = imag[i]-b;
                    real[i] += a;
                    imag[i] += b;
                }
            }

            var frame = new SoundFrame { Energy = (float)Math.Sqrt(power/size) };
            double total = 1e-12, centroid = 0, bass = 0, flux = 0, magnitude = 1e-10;
            for (int i = 2; i < size/2; i++)
            {
                double hz = i * (double)rate / size;
                if (hz > 10000) break;
                double p = real[i]*real[i] + imag[i]*imag[i];
                double m = Math.Sqrt(p);
                total += p;
                centroid += hz * p;
                if (hz < 180) bass += p;
                flux += Math.Max(0, m-last[i]);
                magnitude += m;
                last[i] = m;
                if (hz < 100 || hz > 3200 || m < 1e-5) continue;
                // Spectral peaks with sub-bin interpolation reduce pitch smearing.
                double right = Math.Sqrt(real[i+1]*real[i+1]+imag[i+1]*imag[i+1]);
                double left = last[i-1];
                if (m <= left || m <= right) continue;
                double peak = i + .5*(left-right)/(left-2*m+right);
                double midi = 69 + 12*Math.Log(peak*rate/size/440, 2);
                int pitch = (int)Math.Round(midi);
                frame.Chroma[pitch%12] += (float)m;
                if (hz >= 200 && hz <= 1800)
                    frame.Lead[pitch%12] += (float)(m*m);
            }
            frame.Bass = (float)(bass/total);
            frame.Brightness = (float)Math.Min(1, Math.Sqrt(centroid/total/3500));
            frame.Attack = (float)(flux/magnitude);
            frame.Normalize();
            return frame;
        }
    }

    internal sealed class SoundFrame
    {
        public readonly float[] Chroma = new float[12], Lead = new float[12];
        public float Energy, Attack, Brightness, Bass, Tension, Valence;

        public static void Unit(float[] vector)
        {
            double sum = 0;
            foreach (float x in vector) sum += x*x;
            if (sum <= 0) return;
            float scale = (float)(1/Math.Sqrt(sum));
            for (int i = 0; i < vector.Length; i++) vector[i] *= scale;
        }

        public void Normalize()
        {
            Unit(Chroma);
            Unit(Lead);
            float major = 0, minor = 0;
            for (int i = 0; i < 12; i++)
            {
                float root = Chroma[i], fifth = Chroma[(i+7)%12];
                major = Math.Max(major, root*fifth*Chroma[(i+4)%12]);
                minor = Math.Max(minor, root*fifth*Chroma[(i+3)%12]);
                Tension += root*(Chroma[(i+1)%12]+.5f*Chroma[(i+6)%12]);
            }
            Tension = Math.Min(1, Tension);
            Valence = (major-minor)/(.04f+major+minor);
        }
    }
}
