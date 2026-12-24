using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Neon.Rhythm
{
    [RequireComponent(typeof(RhythmEvents))]
    public sealed class RhythmPlayer : MonoBehaviour
    {
        public AudioClip track;
        public string filePath;
        public bool showPanel;
        public bool manualStart;
        public bool repeat;
        public bool Busy => loading || preparing;
        public bool Paused => paused;
        public string Status => status;
        public int Lap { get; private set; }
        public double First { get; private set; }
        public double Duration => source.clip ? (double)source.clip.samples/source.clip.frequency : double.PositiveInfinity;
        [Header("Grid - BPM counts beats per minute")]
        public bool automatic = true;
        [Range(30, 300)] public float bpm = 120;
        [Min(0)] public float firstBeatSeconds;
        [Range(1, 16)] public int beatsPerBar = 4;
        [Range(1, 8)] public int stepsPerBeat = 2;
        [Header("Detection")]
        [Range(40, 120)] public int minimumBpm = 75;
        [Range(121, 300)] public int maximumBpm = 180;
        [Range(0.05f, 1)] public float confidenceThreshold = 0.35f;
        [Range(4, 20)] public float windowSeconds = 8;
        [Range(0, 6)] public float previewSeconds = 2;
        [Range(1.1f, 4)] public float contrastThreshold = 1.65f;
        [Range(0, 1)] public float volume = 0.65f;

        public RhythmEvents Events { get; private set; }
        public AudioClip ActiveClip => source ? source.clip : null;
        public int Meter { get; private set; }
        public int Subdivision { get; private set; }
        public double Position { get; private set; }
        public double Intensity => analysis?.Intensity ?? 0;
        public double Confidence { get; private set; }
        public double Tempo => grid?.Bpm ?? bpm;
        AudioSource source;
        AudioClip owned;
        BeatGrid grid;
        TempoAnalyzer analysis;
        float[] buffer;
        int cursor, frames;
        double start, nextEstimate, lastMarker;
        bool paused, loading;
        string status = "";

        Coroutine preparation;
        WorldRhythm world;
        bool preparing;

        void Awake()
        {
            Events = GetComponent<RhythmEvents>();
            world = GetComponent<WorldRhythm>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
        }

        void Start()
        {
            if (manualStart) return;
            if (string.IsNullOrWhiteSpace(filePath)) Play(track);
            else { Play(null); LoadFile(filePath); }
        }

        public void LoadFile(string path)
        {
            if (loading) return;
            path = path.Trim().Trim('"');
            if (!File.Exists(path)) { status = "File not found"; return; }
            var type = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".wav" => AudioType.WAV,
                ".ogg" => AudioType.OGGVORBIS,
                ".mp3" => AudioType.MPEG,
                _ => AudioType.UNKNOWN
            };
            if (type == AudioType.UNKNOWN) { status = "Use WAV, OGG or MP3"; return; }
            StartCoroutine(Decode(new Uri(Path.GetFullPath(path)).AbsoluteUri, type));
        }

        IEnumerator Decode(string uri, AudioType type)
        {
            loading = true;
            using var request = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            ((DownloadHandlerAudioClip)request.downloadHandler).compressed = false;
            yield return request.SendWebRequest();
            loading = false;
            if (request.result != UnityWebRequest.Result.Success)
            {
                status = request.error;
                yield break;
            }
            var clip = DownloadHandlerAudioClip.GetContent(request);
            if (!clip || clip.samples < 1) { status = "Cannot decode file"; yield break; }
            Play(clip);
            owned = clip;
        }

        public void Play(AudioClip clip)
        {
            if (preparation != null) StopCoroutine(preparation);
            preparing = false;
            source.Stop();
            source.clip = clip;
            if (owned && owned != clip) { Destroy(owned); owned = null; }
            Events.ResetTrack();
            paused = false;
            Position = cursor = 0;
            lastMarker = 0;
            analysis = null;
            Confidence = 0;
            status = clip ? (string.IsNullOrEmpty(clip.name) ? "Local track" : clip.name) : "Silent clock";
            if (clip && clip.loadType == AudioClipLoadType.DecompressOnLoad)
            {
                frames = Math.Max(1, clip.frequency / 100);
                buffer = new float[frames * clip.channels];
                analysis = new TempoAnalyzer((double)frames / clip.frequency, windowSeconds);
                Scan(windowSeconds, false);
                Estimate();
            }
            else if (clip) status = "Set Decompress On Load for analysis";
            bool detected = automatic && Confidence >= confidenceThreshold;
            double initialPhase = analysis?.Phase ?? 0;
            Meter = beatsPerBar;
            Subdivision = stepsPerBeat;
            Lap = 0;
            First = detected ? analysis.Phase : firstBeatSeconds;
            grid = new BeatGrid(First,
                detected ? analysis.Bpm : bpm, beatsPerBar, stepsPerBeat);
            grid.Tick += Events.Receive;
            // Rewind the analysis window so preview events start at the beginning.
            if (analysis != null)
            {
                cursor = 0;
                analysis = new TempoAnalyzer((double)frames / clip.frequency, windowSeconds);
            }
            nextEstimate = windowSeconds;
            if (analysis != null && world && world.enabled)
            {
                preparing = true;
                preparation = StartCoroutine(Prepare(clip, detected ? initialPhase : firstBeatSeconds));
            }
            else Schedule(clip);
        }

        IEnumerator Prepare(AudioClip clip, double first)
        {
            yield return world.Prepare(clip,first,grid.Bpm,Meter,Events);
            preparing = false;
            if (Events.Map == null) status = "Analysis unavailable";
            Schedule(clip);
        }

        void Schedule(AudioClip clip)
        {
            start = AudioSettings.dspTime + 0.15;
            source.volume = volume;
            source.loop = repeat;
            if (clip) source.PlayScheduled(start);
        }

        void Scan(double until, bool preview)
        {
            var clip = source.clip;
            int end = (int)Math.Min(clip.samples, until * clip.frequency);
            while (cursor + frames <= end)
            {
                if (!clip.GetData(buffer, cursor))
                {
                    status = "PCM unavailable - manual grid";
                    analysis = null;
                    return;
                }
                double power = 0;
                foreach (float sample in buffer) power += sample * sample;
                analysis.Push(Math.Sqrt(power / buffer.Length));
                cursor += frames;
                double t = (double)cursor / clip.frequency;
                double ratio = analysis.Contrast;
                if (preview && t > 3 && t - lastMarker > 1 && analysis.Intensity > 0.001 &&
                    (ratio > contrastThreshold || ratio < 1 / contrastThreshold))
                {
                    lastMarker = t;
                    Events.Preview(t, ratio > 1);
                }
            }
        }

        void Estimate()
        {
            analysis?.Estimate(minimumBpm, maximumBpm, bpm);
            Confidence = analysis?.Confidence ?? 0;
        }

        void Update()
        {
            if (preparing || grid == null || paused) return;
            source.volume = volume;
            double time = AudioSettings.dspTime - start;
            if (time < 0) return;
            var clip = source.clip;
            double length = clip ? (double)clip.samples / clip.frequency : double.PositiveInfinity;
            if (repeat && time >= length)
            {
                int loops = (int)(time / length);
                Lap += loops;
                time -= length*loops;
                start += length*loops;
                cursor = 0;
                nextEstimate = windowSeconds;
                lastMarker = 0;
                if (analysis != null)
                    analysis = new TempoAnalyzer((double)frames/clip.frequency,windowSeconds);
                grid = new BeatGrid(First, grid.Bpm, Meter, Subdivision);
                grid.Tick += Events.Receive;
                Events.Rewind();
            }
            Position = Math.Min(time, length);
            if (analysis != null)
            {
                Scan(Position + previewSeconds, true);
                if (Position + previewSeconds >= nextEstimate)
                {
                    nextEstimate = Position + previewSeconds + 1;
                    Estimate();
                    if (analysis != null && !(repeat && Events.Map != null) && automatic && Confidence >= confidenceThreshold)
                        grid.Follow(analysis.Bpm, analysis.Phase);
                }
            }
            Events.Sample(Position);
            grid.Advance(Position);
            if (time >= length) { grid = null; status = "Finished"; }
        }

        public void TogglePause()
        {
            if (preparing || grid == null || AudioSettings.dspTime < start) return;
            paused = !paused;
            if (paused)
            {
                Position = AudioSettings.dspTime - start;
                source.Pause();
            }
            else
            {
                start = AudioSettings.dspTime - Position;
                source.UnPause();
            }
        }

        void OnDisable()
        {
            if (source && grid != null && !paused)
            {
                source.Pause();
                paused = true;
            }
        }

        void OnDestroy()
        {
            if (owned) Destroy(owned);
            if (source) Destroy(source);
        }

        void OnGUI()
        {
            if (!showPanel) return;
            if (preparing) GUI.Box(new Rect(12,Screen.height/2,280,32), $"Анализ композиции   {world.Progress:P0}");
            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(510, Screen.width-24), 122), GUI.skin.box);
            var p = Events.Current;
            GUILayout.Label($"PULSE   {Tempo:F1} BPM    BAR {p.Bar}    BEAT {p.Beat}    STEP {p.Step}    {Position:F2}s");
            GUILayout.Label($"{status}   |   confidence {Confidence:P0}   |   RMS ahead {Intensity:F3}");
            filePath = GUILayout.TextField(filePath);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(loading ? "Loading..." : "Load local file")) LoadFile(filePath);
#if UNITY_EDITOR
            if (GUILayout.Button("Browse"))
            {
                string path = UnityEditor.EditorUtility.OpenFilePanel("Track", "", "");
                if (path.Length > 0) LoadFile(filePath = path);
            }
#endif
            if (GUILayout.Button(paused ? "Resume" : "Pause")) TogglePause();
            if (GUILayout.Button("Restart")) Play(source.clip);
            if (GUILayout.Button("Silent")) Play(null);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
