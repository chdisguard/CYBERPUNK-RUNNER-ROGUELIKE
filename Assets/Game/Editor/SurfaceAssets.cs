using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine.Rendering.Universal;
using Neon.Surface;
using System.IO;
using System.Reflection;

// Deliberate authoring command. Existing edited prefabs and clips are never overwritten.
public static class SurfaceAssets
{
    const string Root="Assets/Game/";
    const string Art=Root+"PixelArt/Resources/Sprites/Enemies/";
    const string Units=Root+"Resources/Runners/";
    static Sprite Frame(string n)
    {
        string kind=n.TrimEnd("0123456789".ToCharArray());
        if(kind=="Wreck")kind="Truck";
        return AssetDatabase.LoadAssetAtPath<Sprite>(Art+kind+"/"+n+".png");
    }

    [MenuItem("Tools/Surface/Create missing assets")]
    public static void Bake()
    {
        Directory.CreateDirectory(Units);
        Directory.CreateDirectory(Root+"Animations");
        Directory.CreateDirectory(Root+"Resources");
        AssetDatabase.Refresh();
        var defaults=new Balance();
        for(int i=0;i<defaults.hp.Length;i++)
        {
            Kind k=(Kind)i;
            string path=Units+k+".prefab";
            if(File.Exists(path)) continue;
            var go=new GameObject(k.ToString());
            var skin=go.AddComponent<UnitSkin>();
            skin.kind=k;
            skin.health=defaults.hp[i];
            skin.hover=0;
            skin.aimRadius=k==Kind.Cop || k==Kind.Bike ? 19 : 12;
            skin.sparks=k==Kind.Ninja || k==Kind.Shell ? new Color(.3f,.95f,1) : new Color(1,.32f,.08f);
            var sr=go.GetComponent<SpriteRenderer>();
            sr.sortingLayerName="Actors";
            sr.sprite=Frame(k+"0");
            if (!sr.sprite) { Object.DestroyImmediate(go); throw new System.Exception("Missing "+k); }
            if(k==Kind.Truck) skin.broken=new[]{Frame("Wreck0"),Frame("Wreck1"),Frame("Wreck2"),Frame("Wreck3")};
            Directory.CreateDirectory(Root+"Animations/"+k);
            string name=Root+"Animations/"+k+"/"+k;
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(name+".controller");
            if(!controller)
            {
                var clip=new AnimationClip {frameRate=10};
                var keys=new ObjectReferenceKeyframe[5];
                for(int f=0;f<=4;f++)
                    keys[f]=new ObjectReferenceKeyframe {time=f*.1f,value=Frame(k+(f%4).ToString())};
                AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("",typeof(SpriteRenderer),"m_Sprite"),keys);
                var cfg=AnimationUtility.GetAnimationClipSettings(clip);
                cfg.loopTime=true;
                AnimationUtility.SetAnimationClipSettings(clip,cfg);
                AssetDatabase.CreateAsset(clip,name+".anim");
                controller=AnimatorController.CreateAnimatorControllerAtPathWithClip(name+".controller",clip);
            }
            go.AddComponent<Animator>().runtimeAnimatorController=controller;
            PrefabUtility.SaveAsPrefabAsset(go,path);
            Object.DestroyImmediate(go);
        }
        var camera=Camera.main;
        var pixel=camera.GetComponent<PixelPerfectCamera>() ?? camera.gameObject.AddComponent<PixelPerfectCamera>();
        pixel.assetsPPU=32;
        pixel.refResolutionX=480;
        pixel.refResolutionY=270;
        pixel.cropFrame=PixelPerfectCamera.CropFrame.None;
        camera.orthographic=true;
        camera.orthographicSize=270f/64;
        camera.transform.position=new Vector3(0,0,-10);
        camera.backgroundColor=new Color(.025f,.02f,.08f);
        EditorUtility.SetDirty(pixel);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(camera.gameObject.scene);
        AssetDatabase.SaveAssets();
        CreateMixer();
    }

    static void CreateMixer()
    {
        const string file=Root+"Resources/SurfaceMix.mixer";
        if(File.Exists(file)) return;
        var type=typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
        if(type==null) foreach(var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            if((type=assembly.GetType("UnityEditor.Audio.AudioMixerController"))!=null) break;
        var method=type?.GetMethod("CreateMixerControllerAtPath",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,new[]{typeof(string)},null);
        method?.Invoke(null,new object[]{file});
    }
}