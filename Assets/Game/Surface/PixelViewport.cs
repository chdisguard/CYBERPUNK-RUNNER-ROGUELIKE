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

        public void Resize()
        {
            camera.orthographicSize=270f/64;
            float width=270f*camera.aspect;
            camera.transform.position=new Vector3((Mathf.Round(width*.5f)-240)/32,0,-10);
        }

        public Vector2 Aim(Vector2 mouse)
        {
            var point=camera.ScreenToWorldPoint(new Vector3(mouse.x,mouse.y,10));
            return new Vector2(point.x*32+240,135-point.y*32);
        }

        public void Dispose(){if(camera)camera.ResetAspect();}
    }
}
