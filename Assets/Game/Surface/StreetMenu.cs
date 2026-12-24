using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using System;

namespace Neon.Surface
{
    internal sealed class StreetMenu
    {
        readonly GameObject canvas;
        readonly Font font;
        readonly SoundBoard audio;
        readonly SurfaceGame game;
        readonly Color ink=new Color32(9,7,27,244),panel=new Color32(44,34,73,255);
        readonly Color ice=SurfaceView.Ice,pink=SurfaceView.Rose;
        readonly string[] levels={"ЛАЙТ","ПУЛЬС","ПЕРЕГРУЗ"};
        public Text message;
        InputField field;
        public StreetMenu(SurfaceGame owner, SoundBoard sound)
        {
            game=owner;audio=sound;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvas=new GameObject("Street UI",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.transform.SetParent(owner.transform,false);
            var screen=canvas.GetComponent<Canvas>();screen.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(960,540);
            scaler.matchWidthOrHeight=.5f;
            if(!EventSystem.current)
            {
                var events=new GameObject("Street input",typeof(EventSystem),typeof(InputSystemUIInputModule));
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        T Node<T>(string name,float x,float y,float w,float h,Transform parent=null) where T:Graphic
        {
            var obj=new GameObject(name,typeof(RectTransform));
            var rect=(RectTransform)obj.transform;
            rect.SetParent(parent?parent:canvas.transform,false);
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=parent?Vector2.zero:new Vector2(x+w/2-480,270-y-h/2);
            return obj.AddComponent<T>();
        }

        Image Box(int x,int y,int w,int h,Color c)
        {
            var bg=Node<Image>("Panel",x,y,w,h);bg.color=c;return bg;
        }
        Text Label(string text,int x,int y,int w,int h,int size,Color color,Transform parent=null)
        {
            var t=Node<Text>(text,x,y,w,h,parent);
            t.font=font;t.fontSize=size;t.fontStyle=FontStyle.Bold;
            t.alignment=TextAnchor.MiddleCenter;t.color=color;t.text=text;t.raycastTarget=false;
            return t;
        }
        void Button(string text,int x,int y,int w,int h,Action action,bool on=false)
        {
            var bg=Box(x,y,w,h,on?ice:panel);
            var btn=bg.gameObject.AddComponent<Button>();
            var colors=btn.colors;
            colors.highlightedColor=new Color(.8f,.84f,1);
            colors.pressedColor=pink;
            btn.colors=colors;
            btn.targetGraphic=bg;
            btn.onClick.AddListener(()=>{audio.Play("Tap");action();});
            Label(text,x,y,w,h,16,on?ink:Color.white);
        }

        public void Hide()
        {
            canvas.SetActive(false);
            foreach(Transform child in canvas.transform)ObjectDestroy(child.gameObject);
            message=null;
        }
        static void ObjectDestroy(GameObject obj){obj.SetActive(false);UnityEngine.Object.Destroy(obj);}
        void StartPage()
        {
            Hide();canvas.SetActive(true);
            Box(30,26,480,486,ink);Box(30,26,5,486,pink);
            Label("01    /    ПОВЕРХНОСТЬ      •      БЕСКОНЕЧНЫЙ ЗАБЕГ",45,44,445,26,14,ice);
            Label("НЕОН",57,69,208,79,63,pink);
            Label("НЕОН",61,65,208,79,63,Color.white);
            Label("СДВИГ",246,68,230,76,58,ice);
            Box(61,148,417,2,pink);
        }

        public void Main()
        {
            StartPage();
            for(int i=0;i<3;i++)
            {
                int index=i;
                Button(levels[i],61+i*141,171,135,36,()=>{game.difficulty=index;Main();},game.difficulty==i);
            }
            Button("ИГРАТЬ     /     SKYLINE",61,225,417,49,()=>game.Begin(false),true);
            var bg=Box(61,290,417,36,panel);
            field=bg.gameObject.AddComponent<InputField>();
            field.targetGraphic=bg;
            var t=Label("",0,0,399,35,14,Color.white,bg.transform);
            t.alignment=TextAnchor.MiddleLeft;
            field.textComponent=t;
            field.placeholder=Label("Вставь путь к WAV, MP3 или OGG",0,0,395,35,14,Color.gray,bg.transform);
            field.text=game.path;
            field.onValueChanged.AddListener(value=>game.path=value);
            Button("СВОЙ ТРЕК",61,337,205,38,()=>game.Begin(false,false,true));
            Button("ТРЕНИРОВКА",273,337,205,38,()=>game.Begin(true));
            Button("НАСТРОЙКИ",61,390,417,35,Settings);
            message=Label(game.error,50,427,437,28,14,pink);
            Label($"ЛУЧШИЙ ЗАБЕГ     {game.record:0000000}",55,459,431,26,16,ice);
            Box(540,436,390,76,ink);
            Label("W / ПРОБЕЛ   —   ПРЫЖОК      S / CTRL   —   СЛАЙД",541,440,388,20,13,Color.white);
            Label("ЛКМ   —   МЕЧ ×3      ПКМ   —   ВЫСТРЕЛ",541,462,388,20,13,ice);
            Label("ПУСТОЙ МАГАЗИН    /    ПКМ В ТАКТ",541,484,388,20,13,Color.white);
        }

        void Settings()
        {
            StartPage();
            void Option(string caption,int y,Action<int> change)
            {
                Button("−",64,y,46,42,()=>{change(-1);Settings();});
                Label(caption,113,y,312,42,17,Color.white);
                Button("+",430,y,46,42,()=>{change(1);Settings();});
            }
            Option($"МУЗЫКА   {game.Volume:P0}",185,d=>audio.SetLevels(Mathf.Clamp01(game.Volume+d*.05f),audio.Level));
            Option($"ЭФФЕКТЫ   {audio.Level:P0}",245,d=>audio.SetLevels(game.Volume,Mathf.Clamp01(audio.Level+d*.05f)));
            Option($"СМЕЩЕНИЕ   {game.balance.offsetMs} мс",305,d=>{
                game.balance.offsetMs=Mathf.Clamp(game.balance.offsetMs+d*5,-150,150);
                PlayerPrefs.SetInt("Surface.offset",game.balance.offsetMs);
            });
            Label("Увеличь смещение, если нажимаешь после доли.",45,358,446,34,14,ice);
            Button(game.ShowMeter?"МЕТРОНОМ    /    ВКЛ   [M]":"МЕТРОНОМ    /    ВЫКЛ   [M]",
                61,385,417,35,()=>{game.ToggleMeter();Settings();},game.ShowMeter);
            Button("ГОТОВО",61,432,417,43,Main,true);
        }

        public void Loading()
        {
            StartPage();message=Label("АНАЛИЗ КОМПОЗИЦИИ",50,255,433,44,20,ice);
        }
        public void Summary(bool lost,int score,Runner hero,int best)
        {
            StartPage();
            Label(lost?"СИГНАЛ ПОТЕРЯН":"ПАУЗА",50,181,433,40,28,lost?pink:ice);
            Label($"ОЧКИ  {score:000000}    /    РЕКОРД  {best:000000}",50,231,433,40,17,Color.white);
            Label($"УНИЧТОЖЕНО  {hero.Kills}      •      ДОЛЕЙ  {(int)hero.Now}",50,272,433,32,15,ice);
            Button(lost?"ЕЩЁ РАЗ    [ R ]":"ПРОДОЛЖИТЬ",60,331,420,48,()=>game.Resume(lost),true);
            Button("ГЛАВНОЕ МЕНЮ",60,395,420,42,game.Menu);
        }
    }
}