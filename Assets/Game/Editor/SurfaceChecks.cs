using Neon.Surface;
using UnityEngine;
using UnityEditor;

internal static class SurfaceChecks
{
    [MenuItem("Tools/Surface/Check resources")]
    public static void Check()
    {
        foreach(Kind k in System.Enum.GetValues(typeof(Kind)))
            if(k<Kind.Bolt && !Resources.Load<GameObject>("Runners/"+k))Debug.LogError("Missing "+k);
        if(!Resources.Load<AudioClip>("Sound/Music/Skyline"))Debug.LogError("Missing soundtrack");
    }

    [MenuItem("Tools/Surface/Check combat")]
    public static void Combat()
    {
        void Require(bool ok,string rule){if(!ok)throw new System.Exception(rule);}
        var b=new Balance();
        var hero=new Runner(b,0);
        hero.Motion.Down(b);
        hero.Motion.Jump(b);
        hero.Held=true;
        hero.Advance(.4f);
        hero.Slash();
        hero.Shoot(0);
        Require(hero.Ammo==1 && hero.Cutting && hero.Height>20,"Air reload");
        hero.Motion.Down(b);
        hero.Advance(.55f);
        Require(hero.Sliding && hero.Cutting,"Dive to slide");
        hero.Motion.Jump(b);
        hero.Advance(.68f);hero.Slash();
        Require(hero.Swing==1,"Sword recovery");
        hero.Advance(1.41f);hero.Slash();
        hero.Advance(2.42f);hero.Slash();
        Require(hero.Jumping && hero.Combo==3,"Slide jump and combo");
        var laser=new Encounter(new Pattern(Kind.Laser,4,b,0,0,4,1),0,b);
        hero=new Runner(b,0);
        hero.Advance(2.5f);laser.Tick(2.5f,hero);
        var position=laser.Actors[0].Pos;
        hero.Motion.Jump(b);hero.Held=true;
        for(int i=1;i<=59;i++){hero.Advance(2.5f+i*.025f);laser.Tick(hero.Now,hero);}
        hero.Advance(4);hero.Slash();laser.Tick(4,hero);
        Require(laser.Actors[0].Pos==position && laser.Actors[0].Gone && hero.Life==b.health,"Laser priority");
        var task=new Pattern(Kind.Shell,4,b,160,50,2,1);
        var shell=new Encounter(task,0,b);
        shell.Tick(1,hero);shell.Actors[0].Hit(hero);
        shell.Tick(16,hero);
        Require(shell.Resume(16,task) && shell.Actors[0].Health==2,"Persistent shell");
        var director=new Conductor(b,4,new SurfacePacing.Mode(0,0,0,.24f,3),71);
        var live=new System.Collections.Generic.List<Encounter>();
        var grid=new SurfaceScore(4,1,new SurfacePacing.Direction());
        var first=new Pattern[32];
        int total=0,changed=0;
        for(int i=0;i<64;i++)
        {
            int k=i%32;
            director.Prepare(i,grid,.7f,120);
            if(!director.Take(i,live,out _,out var p))continue;
            if(i<32){first[k]=p;continue;}
            if(first[k].Length==0 || first[k].Main>=Kind.Bolt)continue;
            total++;
            if(p.Length>0 && first[k].Main!=p.Main && first[k].Contact==p.Contact)changed++;
        }
        Debug.Log($"Surface checks: {changed}/{total} changed");
        Require(total>0 && changed*5>=total*4,"Phrase variety");
    }
}
