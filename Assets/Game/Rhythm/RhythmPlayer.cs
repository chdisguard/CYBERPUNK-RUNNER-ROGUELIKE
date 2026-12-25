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
        public float Progress=>preparing && world?world.Progress:0;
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
        public double Intensity => stream?.LevelAt(Position) ?? 0;
        public double Confidence { get; private set; }
        public double Tempo => grid?.Bpm ?? bpm;
        AudioSource source;
        AudioClip owned;
        BeatGrid grid;
        TrackTempo Timeline=>Events.Map?.timeline;
        TempoStream stream;
        float[] buffer;
        int cursor,marker,revision;
        double start;

        public double BeatPosition
        {
            get
            {
                if(Timeline!=null)return Timeline.Beat(Position);
                var p=Events.Current;
                if(p.Bar==0)return 0;
                return (p.Bar-1)*Meter+p.Beat-1+(p.Step-1.0)/Subdivision+(Position-p.Seconds)*p.Bpm/60;
            }
        }
        public double TimingErrorMs=>Math.IEEERemainder(BeatPosition,1)*60000/Tempo;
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
            stream=null;
            buffer=null;
            marker=revision=0;
            Confidence=0;
            Meter=beatsPerBar;
            Subdivision=stepsPerBeat;
            Lap=0;
            First=firstBeatSeconds;
            grid=null;
            status=clip?(string.IsNullOrEmpty(clip.name)?"Local track":clip.name):"Silent clock";
            if(clip && clip.loadType==AudioClipLoadType.DecompressOnLoad)
            {
                stream=CreateStream(clip);
                if(world && world.enabled)
                {
                    preparing=true;
                    preparation=StartCoroutine(Prepare(clip,stream));
                    return;
                }
                Prime(clip);
            }
            else if(clip)status="Set Decompress On Load for analysis";
            StartGrid(Confidence>=confidenceThreshold && automatic && stream!=null?stream.Bpm:bpm);
            Schedule(clip);
        }

        TempoStream CreateStream(AudioClip clip)=>new TempoStream(clip.frequency,windowSeconds,
            minimumBpm,maximumBpm,bpm,confidenceThreshold,contrastThreshold);

        void StartGrid(double tempo)
        {
            grid=new BeatGrid(First,tempo,Meter,Subdivision,Timeline);
            grid.Tick+=Events.Receive;
        }

        IEnumerator Prepare(AudioClip clip,TempoStream active)
        {
            yield return world.Prepare(clip,firstBeatSeconds,bpm,Meter,Events,active,automatic);
            if(Timeline!=null)
            {
                First=Timeline.First;
                Confidence=Timeline.ConfidenceAt(0);
                StartGrid(60/(Timeline.Seconds(1)-First));
            }
            else
            {
                status="Analysis unavailable";
                stream=CreateStream(clip);
                Prime(clip);
                StartGrid(automatic && Confidence>=confidenceThreshold && stream!=null?stream.Bpm:bpm);
            }
            preparing=false;
            Schedule(clip);
        }

        void Schedule(AudioClip clip)
        {
            start = AudioSettings.dspTime + 0.15;
            source.volume = volume;
            source.loop = repeat;
            if (clip) source.PlayScheduled(start);
        }

        void Prime(AudioClip clip)
        {
            cursor=revision=0;
            buffer=new float[stream.Frames*clip.channels];
            Scan(windowSeconds);
            Confidence=stream?.Confidence??0;
            revision=stream?.Revision??0;
            if(automatic && Confidence>=confidenceThreshold && stream!=null)First=stream.Phase;
        }

        void Scan(double until)
        {
            var clip=source.clip;
            int end=(int)Math.Min(clip.samples,until*clip.frequency);
            while(cursor+stream.Frames<=end)
            {
                if(!clip.GetData(buffer,cursor))
                {
                    status="PCM unavailable - manual grid";
                    stream=null;
                    return;
                }
                stream.Push(buffer,0,stream.Frames,clip.channels);
                cursor+=stream.Frames;
            }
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
                marker=0;
                if(Timeline==null && stream!=null)
                {
                    stream=CreateStream(clip);
                    Prime(clip);
                }
                StartGrid(Timeline!=null?60/(Timeline.Seconds(1)-First):
                    automatic && stream!=null && Confidence>=confidenceThreshold?stream.Bpm:bpm);
                Events.Rewind();
            }
            Position = Math.Min(time, length);
            if(Timeline!=null)Confidence=Timeline.ConfidenceAt(Position);
            else if(stream!=null)
            {
                Scan(Position+previewSeconds);
                if(stream!=null && revision!=stream.Revision)
                {
                    revision=stream.Revision;
                    Confidence=stream.Confidence;
                    if(automatic && Confidence>=confidenceThreshold)grid.Follow(stream.Bpm,stream.Phase);
                }
            }
            stream?.Preview(Position+previewSeconds,ref marker,Events);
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
