using UnityEngine;

namespace Neon.Surface
{
    // Prefab owns presentation and authored stats. Run state stays in Actor.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class UnitSkin : MonoBehaviour
    {
        public Kind kind;
        [Min(1)] public int health=1;
        public float warningBeats=1;
        public Color sparks=new Color(1,.27f,.1f);
        public Sprite[] broken;
        public float aimRadius=12;
        public float hover;
    }
}
