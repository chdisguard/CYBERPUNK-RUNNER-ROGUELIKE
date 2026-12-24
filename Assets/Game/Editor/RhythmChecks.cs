using System;
using Neon.Rhythm;
using UnityEditor;

internal static class RhythmChecks
{
    [MenuItem("Tools/Rhythm/Run checks")]
    static void Check()
    {
        var grid = new BeatGrid(0.25, 120, 3, 2);
        int ticks = 0;
        grid.Tick += p =>
        {
            ticks++;
            if (ticks == 7 && (p.Bar != 2 || p.Beat != 1 || p.Step != 1 || p.Seconds != 1.75))
                throw new Exception("Invalid second bar");
        };
        grid.Advance(0.24);
        if (ticks != 0) throw new Exception("Early start");
        grid.Advance(1.75);
        grid.Advance(1.75);
        if (ticks != 7) throw new Exception("Skipped or duplicate ticks");
        grid.TargetBpm = 60;
        grid.Advance(3.75);
        if (ticks != 14 || grid.Bpm != 60) throw new Exception("Tempo change");

        foreach (int bpm in new[] { 90, 120, 128, 150 })
        {
            var analyzer = new TempoAnalyzer(0.01, 8);
            double interval = 6000.0 / bpm;
            for (int i = 0; i < 1600; i++)
            {
                double distance = Math.IEEERemainder(i - 12, interval);
                analyzer.Push(Math.Abs(distance) < 0.5 ? 1 : 0);
            }
            analyzer.Estimate(75, 180, 120);
            if (Math.Abs(analyzer.Bpm - bpm) > 1 || Math.Abs(analyzer.Phase - 0.12) > 0.03 ||
                analyzer.Confidence < 0.35)
                throw new Exception($"Tempo or phase mismatch at {bpm} BPM");
            for (int i = 0; i < 800; i++) analyzer.Push(0);
            analyzer.Estimate(75, 180, 120);
            if (analyzer.Confidence != 0) throw new Exception("False detection in silence");
        }
        if (MusicContext.IntroLength(new[] {.1,.1,.1,.1,.1,.5,.5}, 4, 2) != 5 ||
            MusicContext.IntroLength(new[] {0d,0,0,0,.5,.5}, 4, 2) != 0 ||
            MusicContext.IntroLength(new[] {.1,.1,.1,.1,.5,.1}, 4, 2) != 0)
            throw new Exception("Intro");
        MapChecks.Run();
        UnityEngine.Debug.Log("Rhythm checks passed");
    }
}
