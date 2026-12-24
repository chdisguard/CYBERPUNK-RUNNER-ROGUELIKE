using UnityEngine;

namespace Neon.Rhythm
{
    [RequireComponent(typeof(RhythmPlayer), typeof(RhythmEvents))]
    public sealed class RhythmDisplay : MonoBehaviour
    {
        public Color calm = new Color(.2f,.94f,1);
        public Color driving = new Color(.73f,.45f,1);
        public Color intense = new Color(1,.17f,.52f);
        RhythmPlayer player;
        RhythmEvents bus;
        public bool showGraphs = true;
        readonly MusicGraphs graphs = new MusicGraphs();
        IntroCue intro;
        GUIStyle label;

        void OnEnable()
        {
            player = GetComponent<RhythmPlayer>();
            bus = GetComponent<RhythmEvents>();
            bus.LongIntro += ShowIntro;
            bus.ResetTimeline += Clear;
        }

        void OnDisable()
        {
            graphs.Dispose();
            bus.LongIntro -= ShowIntro;
            bus.ResetTimeline -= Clear;
        }

        void ShowIntro(IntroCue value) => intro = value;
        void Clear() { graphs.Dispose(); intro = default; }

        static void Fill(float x, float y, float width, float height, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        }

        void OnGUI()
        {
            if (player.Meter == 0) return;
            if (showGraphs && bus.Map != null) graphs.Controls(player.showPanel);
            if (Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            var p = bus.Current;
            float drive = bus.Mood.Drive;
            var accent = drive < .5f ? Color.Lerp(calm,driving,drive*2) : Color.Lerp(driving,intense,2*drive-1);
            string mood = $"НАПОР {drive:P0}";
            if (showGraphs && bus.Map != null)
                graphs.Draw(bus.Map,player.Position,player.showPanel);
            float width = Mathf.Min(700, Screen.width - 16);
            float left = (Screen.width-width)/2;
            float top = Screen.height - 98;
            float cell = (width-24)/player.Meter;
            float phase = Mathf.Clamp01((float)((player.Position-p.Seconds)*p.Bpm/60)
                + (p.Step-1f)/player.Subdivision);
            Color saved = GUI.color;
            Fill(left, top, width, 86, new Color(.025f,.02f,.08f,.96f));
            left += 12;
            GUI.color = accent;
            label.fontSize = width < 440 ? 11 : 14;
            GUI.Label(new Rect(left,top+4,width-20,24),
                $"{mood}    /    {player.Tempo:F1} BPM    /    ТАКТ {p.Bar}    /    {p.Beat} · {player.Meter}",label);
            for (int i = 0; i < player.Meter; i++)
            {
                float x = left + i*cell;
                float h = i == 0 ? 20 : 14;
                bool active = i+1 == p.Beat;
                if (active) h += 8*(1-phase);
                Fill(x,top+54-h,cell-4,h,active ? Color.Lerp(accent, Color.white,
                    Mathf.Pow(1-phase,6)) : Color.Lerp(Color.black,accent,.25f));
                for (int j = 1; j < player.Subdivision; j++)
                    Fill(x+(cell-4)*j/player.Subdivision,top+50,1,4,Color.black);
            }
            if (p.Beat > 0) Fill(left+(p.Beat-1+phase)*cell-1,top+55,2,6,Color.white);
            string cue = "";
            if (intro.UntilSeconds > player.Position)
                cue = $"ИНТРО   /   ПРЫЖОК ИЛИ СЛАЙД · {intro.HoldBeats:0.#} д.";
            if (cue.Length == 0 && bus.Map != null)
                cue = $"СЕЙЧАС  {bus.CurrentPhrase.Name}     /     ДАЛЕЕ  {bus.NextPhrase.Name}";
            GUI.color = Color.white;
            label.fontSize = width < 500 ? 10 : 12;
            GUI.Label(new Rect(left,top+61,width-16,23),cue,label);
            GUI.color = saved;
        }
    }
}



namespace Neon.Rhythm
{
    internal sealed class MusicGraphs
    {
        const int W = 1280, H = 46;
        readonly string[] names = { "Напор", "Энергия", "Атаки", "Бас", "Яркость", "Напряжение", "Мажорность" };
        readonly Color[] colors = {
            new Color(1,.27f,.61f), new Color(.26f,.96f,.99f), new Color(1,.75f,.3f),
            new Color(.67f,.54f,1), new Color(.56f,1,.65f), new Color(1,.43f,.36f), new Color(.45f,.73f,1)
        };
        static readonly string[] modes = { "Сигнал", "Скорость /с", "Ускорение /с²", "Сводка" };
        static readonly string[] windows = { "¼ доли", "1 доля", "1 такт", "4 такта", "16 тактов" };
        static readonly string[] summary = { "Напор", "Скорость", "Ускорение", "Изменчивость", "Интеграл", "Средний напор" };
        int mode;
        MusicWindow window = MusicWindow.Beat;
        int Rows => mode == 3 ? summary.Length : names.Length;
        bool Signed(int i) => mode == 1 || mode == 2 || (mode == 3 && (i == 1 || i == 2));
        readonly float[] peaks = new float[7];
        readonly float[] point = new float[7];
        readonly float[] data = new float[7*W];
        static float Top(bool panel) => panel ? 136 : 10;
        static float ToolbarHeight => Screen.width < 850 ? 54 : 28;

        public void Controls(bool panel)
        {
            float width = Mathf.Min(1180,Screen.width-24);
            float left = (Screen.width-width)/2, top = Top(panel);
            bool narrow = Screen.width < 850;
            float size = narrow ? width : width*.49f;
            int selected = GUI.Toolbar(new Rect(left,top,size,24),mode,modes);
            MusicWindow selectedWindow = (MusicWindow)GUI.Toolbar(
                new Rect(narrow ? left : left+width-size,top+(narrow ? 27 : 0),size,24),
                (int)window, windows);
            if (selected == mode && selectedWindow == window) return;
            if (selected == mode && mode == 0) selected = 3;
            mode = selected;
            window = selectedWindow;
            cached = null;
        }

        void Read(MusicMap map, double time)
        {
            var a = map.Evaluate(time);
            if (mode != 0)
            {
                var metrics = map.DynamicsAt(time,window);
                if (mode == 3)
                {
                    point[0] = a.Drive;
                    point[1] = metrics.Velocity.Drive;
                    point[2] = metrics.Acceleration.Drive;
                    point[3] = metrics.Variation;
                    point[4] = metrics.DriveIntegral;
                    point[5] = metrics.Elapsed > 0 ? (float)(metrics.DriveIntegral/metrics.Elapsed) : a.Drive;
                    return;
                }
                a = mode == 1 ? metrics.Velocity : metrics.Acceleration;
            }
            for (int i = 0; i < Rows; i++) point[i] = Channel(a,i);
        }

        Texture2D texture;
        MusicMap cached;
        GUIStyle style;

        public void Dispose()
        {
            if (texture) Object.Destroy(texture);
            cached = null;
        }

        static float Channel(Atmosphere a, int i) => i switch
        {
            0 => a.Drive, 1 => a.Energy, 2 => a.Attack, 3 => a.Bass,
            4 => a.Brightness, 5 => a.Tension, _ => a.Valence
        };

        void Render(MusicMap map)
        {
            Dispose();
            cached = map;
            int height = H*Rows;
            for (int i = 0; i < Rows; i++)
                peaks[i] = mode == 0 || (mode == 3 && (i == 0 || i == 5)) ? 1 : .00001f;
            for (int x = 0; x < W; x++)
            {
                Read(map,x*map.Duration/W);
                for (int i = 0; i < Rows; i++)
                {
                    data[x*7+i] = point[i];
                    peaks[i] = Mathf.Max(peaks[i],Mathf.Abs(point[i]));
                }
            }
            texture = new Texture2D(W,height,TextureFormat.RGBA32,false);
            var pixels = new Color32[W*height];
            for (int x = 0; x < W; x++)
            {
                double time = x*map.Duration/W;

                map.Locate(time,out var phrase,out _);
                Color shade = phrase.Id == 0 ? Color.black : Color.HSVToRGB(phrase.Id*.618f%1,.8f,.17f);
                for (int i = 0; i < Rows; i++)
                {
                    int start = (Rows-1-i)*H;
                    float relative = data[x*7+i]/peaks[i];
                    int zero = Signed(i) ? H/2 : 2;
                    int y = zero+Mathf.RoundToInt((Signed(i) ? H/2-3 : H-6)*relative);
                    int prev = x == 0 ? y : zero+Mathf.RoundToInt((Signed(i) ? H/2-3 : H-6)*data[(x-1)*7+i]/peaks[i]);
                    Color bg = new Color(.028f,.026f,.08f)+shade*.55f;
                    Color fill = Color.Lerp(bg,colors[i],.22f);
                    for (int j = 0; j < H; j++)
                        pixels[(start+j)*W+x] = j >= Mathf.Min(prev,y)-1 && j <= Mathf.Max(prev,y)+1 ? colors[i] :
                            j == zero || (i==6 && j==H/2) ? new Color(.32f,.3f,.46f) :
                            j > Mathf.Min(zero,y) && j < Mathf.Max(zero,y) ? fill : bg;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
        }

        static void Box(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void Draw(MusicMap map, double position, bool panel)
        {
            float top = Top(panel)+ToolbarHeight;
            float height = Mathf.Min(420,Screen.height-top-112);
            if (height < 110) return;
            if (cached != map || !texture) Render(map);
            style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            float width = Mathf.Min(1180,Screen.width-24);
            float left = (Screen.width-width)/2;
            float x = left+172, w = width-182;
            float plot = top+52, h = height-57;
            var area = new Rect(x,plot,w,h);
            Box(new Rect(left,top,width,height),new Color(.025f,.02f,.075f,.97f));
            GUI.DrawTexture(area,texture);
            float X(double t) => x+w*(float)(t/map.Duration);
            var mouse = Event.current.mousePosition;
            bool hover = area.Contains(mouse);
            double instant = hover ? (mouse.x-x)/w*map.Duration : position;
            Read(map,instant);
            map.Locate(instant,out var current,out var next);
            style.fontSize = 12;
            string info = current.Id == 0 ? "—" :
                $"{current.Name} · {current.Occurrence}   [{current.Start:F1}–{current.End:F1} с]   {current.Similarity:P0}";
            GUI.Label(new Rect(left+10,top+3,width-16,22),
                $"{instant:F1} с    /    ФРАЗА  {info}     →    {next.Name}" +
                (next.Id == 0 ? "" : $"  с {next.Start:F1} с"),style);
            GUI.Label(new Rect(left+10,top+26,162,22),mode == 0 ? "ПОВТОРЫ" :
                $"ОКНО {map.WindowSeconds(window):0.###} с",style);
            foreach (var phrase in map.Phrases)
            {
                float px = X(phrase.Start), size = X(phrase.End)-px;
                Box(new Rect(px,top+28,Mathf.Max(1,size-1),20),
                    Color.HSVToRGB(phrase.Id*.618f%1,.76f,.64f));
                if (size >= 14) GUI.Label(new Rect(px+2,top+26,size,22),phrase.Name,style);
            }
            style.fontSize = Mathf.Clamp((int)(h/Rows)-2,8,12);
            for (int i = 0; i < Rows; i++)
            {
                GUI.color = colors[i];
                float y = plot+h*(i+.5f)/Rows-10;
                GUI.Label(new Rect(left+8,y,102,22),mode == 3 ? summary[i] : names[i],style);
                string unit = mode == 3 ? (i == 4 ? " с" : i == 2 ? "/с²" : i == 1 || i == 3 ? "/с" : "") : "";
                GUI.Label(new Rect(left+111,y,62,22),point[i].ToString("0.###")+unit,style);
            }
            if (hover) Box(new Rect(mouse.x,plot,1,h),Color.gray);
            Box(new Rect(X(position),top+25,2,h+27),Color.white);
        }
    }
}
