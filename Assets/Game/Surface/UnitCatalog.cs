using System.Collections.Generic;
using Neon.Rhythm;
using UnityEngine;
using static Neon.Surface.SurfaceView;
using static Neon.Surface.Runner;
using static Neon.Surface.StageSpace;
using static Neon.Surface.Kind;

namespace Neon.Surface
{
    internal sealed class UnitCatalog
    {
        internal readonly Dictionary<Kind,UnitSkin> templates=new();
        internal readonly Dictionary<Kind,RuntimeAnimatorController> overrides=new();

        public UnitCatalog()
        {
            foreach(var prefab in Resources.LoadAll<GameObject>("Runners"))
            {
                var skin=prefab.GetComponent<UnitSkin>();
                templates[skin.kind]=skin;
                overrides[skin.kind]=Resources.Load<RuntimeAnimatorController>("Costumes/"+skin.kind);
            }
        }

        public void LoadStats(Balance rules)
        {
            foreach(var item in templates)
            {
                rules.hp[(int)item.Key]=item.Value.health;
                rules.radius[(int)item.Key]=item.Value.aimRadius;
            }
        }

    }
}
