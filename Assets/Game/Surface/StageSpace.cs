using UnityEngine;
using static Neon.Surface.Runner;

namespace Neon.Surface
{
    // Reference pixels shared by projectile paths, hit detection and presentation.
    public static class StageSpace
    {
        public static float RightEdge=>Mathf.Max(480,Road.Width)+80;
        public static Vector2 ScreenPoint(Vector2 p) =>
            new Vector2(102+p.x-X+Mathf.Max(0,p.x-X-40)*.68f,
                216+p.y-Floor-Mathf.Max(0,100-p.y)*.65f);
    }
}
