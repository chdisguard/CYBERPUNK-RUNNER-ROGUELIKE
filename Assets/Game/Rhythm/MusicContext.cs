using System;
namespace Neon.Rhythm
{
    public readonly struct IntroCue
    {
        public readonly double FromSeconds, UntilSeconds;
        public readonly float HoldBeats;
        public IntroCue(double from, double until, float hold)
        {
            FromSeconds = from;
            UntilSeconds = until;
            HoldBeats = hold;
        }
    }

    public static class MusicContext
    {
        public static int IntroLength(double[] levels, int minimumBeats, double ratio)
        {
            if (levels.Length <= minimumBeats) return 0;
            double sum = 0;
            for (int i = 0; i < minimumBeats; i++) sum += levels[i];
            double mean = sum / minimumBeats;
            // Silence before playback is not an intro.
            if (mean < 0.001) return 0;
            for (int i = 0; i < minimumBeats; i++)
                if (levels[i] > mean * ratio) return 0;
            for (int i = minimumBeats; i + 1 < levels.Length; i++)
                if (Math.Min(levels[i], levels[i+1]) >= mean * ratio) return i;
            return 0;
        }

    }
}
