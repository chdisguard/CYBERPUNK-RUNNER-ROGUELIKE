using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Aseprite;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public class ArtImport : AssetPostprocessor
{
    const string Root="Assets/Game/Art/";
    const string Output=Root+"Generated/Resources/Costumes/";
    static bool Source(string path)=>path.StartsWith(Root)&&path.EndsWith(".aseprite");

    void OnPreprocessAsset()
    {
        if(!Source(assetPath)||assetImporter is not AsepriteImporter a)return;
        a.importMode=FileImportModes.AnimatedSprite;
        a.layerImportMode=LayerImportModes.MergeFrame;
        a.generateAnimationClips=true;
        a.generateModelPrefab=true;
        a.spritePixelsPerUnit=32;
        a.pivotSpace=PivotSpaces.Canvas;
        a.pivotAlignment=(assetPath.Contains("/Body/") || assetPath.Contains("/Hair/"))?SpriteAlignment.BottomCenter:SpriteAlignment.Center;
        a.filterMode=FilterMode.Point;
        a.wrapMode=TextureWrapMode.Clamp;
        a.mipmapEnabled=false;
        var settings=a.GetImporterPlatformSettings(BuildTarget.StandaloneWindows64);
        settings.overridden=true;
        settings.textureCompression=TextureImporterCompression.Uncompressed;
        settings.format=TextureImporterFormat.RGBA32;
        a.SetImporterPlatformSettings(settings);
    }

    static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] from)
    {
        if(imported.Any(Source))EditorApplication.delayCall+=Sync;
    }

    [MenuItem("Tools/Surface/Sync Art")]
    public static void Sync()
    {
        foreach(string guid in AssetDatabase.FindAssets("",new[]{Root}))
        {
            string path=AssetDatabase.GUIDToAssetPath(guid);
            if(Source(path))Bind(path);
        }
        AssetDatabase.SaveAssets();
    }

    static void Bind(string path)
    {
        string name=System.IO.Path.GetFileNameWithoutExtension(path);
        string prefix=Output+name;
        var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
        if(clips.Length==0){Debug.LogWarning("Нет клипов Aseprite "+path);return;}
        var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(prefix+".controller")??
            AnimatorController.CreateAnimatorControllerAtPath(prefix+".controller");
        var machine=ctrl.layers[0].stateMachine;
        foreach(var clip in clips)
        {
            string tag=clip.name;
            var binding=AnimationUtility.GetObjectReferenceCurveBindings(clip).FirstOrDefault(b=>b.type==typeof(SpriteRenderer));
            if(binding.type==null)continue;
            var frames=AnimationUtility.GetObjectReferenceCurve(clip,binding);
            string file=prefix+"_"+tag+".anim";
            var copy=AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
            if(!copy){copy=new AnimationClip();AssetDatabase.CreateAsset(copy,file);}
            copy.frameRate=clip.frameRate;
            AnimationUtility.SetObjectReferenceCurve(copy,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),frames);
            var cfg=AnimationUtility.GetAnimationClipSettings(copy);
            cfg.loopTime=tag is "Run" or "Idle" or "Spin" or "SlideLoop" or "Exposed";
            AnimationUtility.SetAnimationClipSettings(copy,cfg);
            var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==tag)??machine.AddState(tag);
            state.motion=copy;
            if(tag=="Run"||tag=="Spin")machine.defaultState=state;
        }
        string required=(name is "Hero" or "Legs" or "Torso" or "Hair")?"Run JumpStart JumpRise JumpFall Land SlideStart SlideLoop SlideEnd SlideJump Dive Hurt Death":
            name=="Shell"?"Spin Exposed":name=="Sword"?"Slash Parry":name=="Pistol"?"Idle Shoot Reload":"Idle";
        foreach(string tag in required.Split(' '))
            if(!clips.Any(c=>c.name==tag))Debug.LogWarning(name+" — отсутствует тег "+tag+". Проверьте копию в Generated.");
        if(AssetDatabase.LoadAssetAtPath<GameObject>(prefix+".prefab"))return;
        var go=new GameObject(name,typeof(SpriteRenderer),typeof(Animator));
        var sr=go.GetComponent<SpriteRenderer>();
        sr.sortingLayerName="Actors";
        sr.sortingOrder=name switch {"Legs"=>23,"Torso"=>24,"Hair"=>25,"Sword"=>34,"Pistol"=>32,_=>24};
        sr.sprite=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        go.GetComponent<Animator>().runtimeAnimatorController=ctrl;
        void Socket(string label,int x,int y)
        {
            var point=new GameObject(label).transform;
            point.SetParent(go.transform,false);
            point.localPosition=new Vector3(x,y)/32;
        }
        if(name=="Hero"){Socket("Shoulder",0,15);Socket("Grip",7,14);Socket("Muzzle",22,14);}
        else {Socket("Core",0,0);Socket("Armour",14,0);Socket("Emitter",0,-8);}
        PrefabUtility.SaveAsPrefabAsset(go,prefix+".prefab");
        Object.DestroyImmediate(go);
    }

    [MenuItem("Tools/Surface/Make Art Preview")]
    public static void Preview()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        void Place(GameObject obj,float x,float y)
        {
            SceneManager.MoveGameObjectToScene(obj,scene);
            obj.transform.position=new Vector3(x,y,0);
        }
        var camera=new GameObject("Preview camera").AddComponent<Camera>();
        Place(camera.gameObject,0,0);
        camera.transform.position=Vector3.back*10;
        camera.orthographic=true;camera.orthographicSize=2;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.085f,.05f,.16f);
        void Mark(Vector3 pos,float width)
        {
            var dot=new GameObject("Guide").AddComponent<SpriteRenderer>();
            Place(dot.gameObject,pos.x,pos.y);
            dot.sprite=Resources.Load<Sprite>("Sprites/Effects/Dot");
            dot.sortingLayerName="Effects";dot.color=Color.cyan;
            dot.transform.localScale=new Vector3(width,1,1);
        }
        Mark(Vector3.down,220);
        foreach(string name in new[]{"Hero","Shell"})
        {
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Output+name+".prefab"),scene);
            obj.transform.position=name=="Hero"?new Vector3(-1,-1):new Vector3(1,.5f);
            foreach(Transform point in obj.transform)Mark(point.position,2);
        }
        EditorSceneManager.SaveScene(scene,Root+"Preview.unity");
        EditorSceneManager.CloseScene(scene,true);
    }
}
