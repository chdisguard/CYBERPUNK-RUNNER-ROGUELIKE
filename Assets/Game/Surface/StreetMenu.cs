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
        readonly string[] levels={"Лайт","Пульс","Перегруз"};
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
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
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
            t.font=font;t.fontSize=size;t.fontStyle=size>=24?FontStyle.Bold:FontStyle.Normal;
            t.alignment=TextAnchor.MiddleCenter;t.color=color;t.text=text;t.raycastTarget=false;
            return t;
        }
        void Button(string text,int x,int y,int w,int h,Action action,bool on=false)
        {
            var bg=Box(x,y,w,h,on?ice:panel);
            var btn=bg.gameObject.AddComponent<Button>();
            var colors=btn.colors;
            colors.highlightedColor=on?Color.white:new Color(1.5f,1.55f,1.45f);
            colors.pressedColor=new Color(.68f,.78f,.84f);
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
        readonly Color muted=new Color32(176,172,198,255);

        Text Left(string text,int y,int size,Color color)
        {
            var label=Label(text,76,y,352,size+14,size,color);
            label.alignment=TextAnchor.MiddleLeft;
            return label;
        }

        void Row(string caption,string value,int y)
        {
            Left(caption,y,16,muted);
            var label=Label(value,212,y,216,30,16,Color.white);
            label.alignment=TextAnchor.MiddleRight;
        }

        void StartPage(string title)
        {
            Hide();
            canvas.SetActive(true);
            Box(48,34,408,472,ink);
            Left(title,63,32,Color.white);
        }

        public void Main()
        {
            StartPage("");
            var logo=Left("<color=#44FFFF>Neo</color>Runner",61,53,Color.white);
            logo.fontStyle=FontStyle.BoldAndItalic;
            Left("Сложность",145,14,muted);
            for(int i=0;i<3;i++)
            {
                int index=i;
                Button(levels[i],76+i*119,178,114,34,()=>{game.difficulty=index;Main();},game.difficulty==i);
            }
            Button("Играть",76,239,352,50,()=>game.Begin(false),true);
            Button("Свой трек",76,300,171,40,Track);
            Button("Тренировка",257,300,171,40,()=>game.Begin(true));
            Button("Управление",76,350,171,40,Controls);
            Button("Настройки",257,350,171,40,Settings);
            message=Left(game.error,398,14,pink);
            Row("Рекорд",game.record.ToString(),445);
        }

        void Track()
        {
            StartPage("Свой трек");
            Left("Путь к аудиофайлу",166,16,muted);
            var bg=Box(76,207,352,44,panel);
            field=bg.gameObject.AddComponent<InputField>();
            field.targetGraphic=bg;
            var text=Label("",0,0,328,40,14,Color.white,bg.transform);
            text.alignment=TextAnchor.MiddleLeft;
            field.textComponent=text;
            field.placeholder=Label("WAV, MP3 или OGG",0,0,328,40,14,muted,bg.transform);
            field.text=game.path;
            field.onValueChanged.AddListener(value=>game.path=value);
            Button("Играть",76,274,352,46,()=>game.Begin(false,false,true),true);
#if UNITY_EDITOR
            Button("Выбрать файл",76,330,352,40,()=>{
                var path=UnityEditor.EditorUtility.OpenFilePanelWithFilters("Выбрать трек","",new[]{"Музыка","mp3,wav,ogg"});
                if(!string.IsNullOrEmpty(path))field.text=path;
            });
#endif
            Back();
        }

        void Back()=>Button("Назад",76,436,352,42,Main);

        void Controls()
        {
            StartPage("Управление");
            Row("Прыжок","Пробел или W",142);
            Row("Слайд","Ctrl или S",180);
            Row("Пикирование","Ctrl или S в воздухе",218);
            Row("Меч и парирование","ЛКМ",256);
            Row("Выстрел","ПКМ",294);
            Row("Зарядка","ПКМ в такт",332);
            Row("Метроном","M",370);
            Back();
        }

        void Settings()
        {
            StartPage("Настройки");
            void Option(string caption,string value,int y,Action<int> change)
            {
                Left(caption,y+4,16,muted);
                Button("−",268,y,36,38,()=>{change(-1);Settings();});
                Label(value,305,y,86,38,16,Color.white);
                Button("+",392,y,36,38,()=>{change(1);Settings();});
            }
            Option("Музыка",$"{game.Volume:P0}",142,d=>audio.SetLevels(Mathf.Clamp01(game.Volume+d*.05f),audio.Level));
            Option("Эффекты",$"{audio.Level:P0}",197,d=>audio.SetLevels(game.Volume,Mathf.Clamp01(audio.Level+d*.05f)));
            Option("Смещение",$"{game.balance.offsetMs} мс",252,d=>{
                game.balance.offsetMs=Mathf.Clamp(game.balance.offsetMs+d*5,-150,150);
                PlayerPrefs.SetInt("Surface.offset",game.balance.offsetMs);
            });
            Left("Метроном",316,16,muted);
            Button(game.ShowMeter?"Включён":"Выключен",268,312,160,38,()=>{game.ToggleMeter();Settings();},game.ShowMeter);
            Left("Смена регионов",366,16,muted);
            Button(game.Regions?"Включена":"Выключена",268,362,160,38,()=>{game.ToggleRegions();Settings();},game.Regions);
            Back();
        }

        public void Loading()
        {
            StartPage("Загрузка");
            message=Left("Анализ трека",230,18,muted);
        }

        public void Summary(bool lost,int score,Runner hero,int best)
        {
            StartPage(lost?"Забег окончен":"Пауза");
            Row("Очки",score.ToString(),146);
            Row("Рекорд",best.ToString(),188);
            Row("Уничтожено",hero.Kills.ToString(),230);
            Row("Доли",((int)hero.Now).ToString(),272);
            Button(lost?"Ещё раз":"Продолжить",76,355,352,48,()=>game.Resume(lost),true);
            Button("Главное меню",76,415,352,42,game.Menu);
        }
    }
}
