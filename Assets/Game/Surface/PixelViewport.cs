using UnityEngine;

namespace Neon.Surface
{
    // Keep an active camera on Display 1, including when Game view changes size.
    internal sealed class PixelViewport
    {
        readonly Camera camera;
        public PixelViewport(Camera source,Transform parent)
        {
            camera=source;
            camera.targetTexture=null;
            camera.targetDisplay=0;
            camera.enabled=true;
            camera.rect=new Rect(0,0,1,1);
            camera.orthographic=true;
            camera.ResetAspect();
            Resize();
        }

        float zoom=1,drop;
        public Vector2 HudPoint(Vector2 p)=>Pivot+(p-Pivot+Vector2.up*drop)/zoom;
        static readonly Vector2 Pivot=new(102,186);
        public float HudScale=>1/zoom;
        public void Resize(float factor=1,float vertical=0)
        {
            zoom=factor;drop=vertical;
            camera.orthographicSize=270f/(64*zoom);
            float width=270f*camera.aspect;
            var middle=HudPoint(new Vector2(width*.5f,135));
            camera.transform.position=new Vector3((middle.x-240)/32,(135-middle.y)/32,-10);
        }

        public Vector2 Aim(Vector2 mouse)
        {
            var point=camera.ScreenToWorldPoint(new Vector3(mouse.x,mouse.y,10));
            return new Vector2(point.x*32+240,135-point.y*32);
        }

        public void Dispose(){if(camera)camera.ResetAspect();}
    }
}
