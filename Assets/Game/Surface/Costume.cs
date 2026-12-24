using UnityEngine;

namespace Neon.Surface
{
    // One animator per independent layer. Clips only write SpriteRenderer.sprite.
    internal sealed class Costume
    {
        readonly Animator animator;
        readonly SpriteRenderer renderer;
        string playing;
        public bool Available=>animator!=null;
        public void Rotate(float angle)
        {
            if(animator)animator.transform.rotation=Quaternion.Euler(0,0,-angle);
        }
        public void Restart(){playing=null;}
        public readonly Transform Grip,Muzzle,Shoulder;

        public Costume(Transform parent,string name)
        {
            var prefab=Resources.Load<GameObject>("Costumes/"+name);
            if(!prefab)return;
            var instance=Object.Instantiate(prefab,parent);
            animator=instance.GetComponent<Animator>();
            renderer=instance.GetComponent<SpriteRenderer>();
            Grip=instance.transform.Find("Grip");
            Shoulder=instance.transform.Find("Shoulder");
            Muzzle=instance.transform.Find("Muzzle");
        }

        public void Hide(){if(renderer)renderer.enabled=false;}
        public bool Pose(string tag,Vector3 position,Color tint,float speed,string fallback="Run")
        {
            if(!animator)return false;
            if(!animator.HasState(0,Animator.StringToHash("Base Layer."+tag)))tag=fallback;
            if(!animator.HasState(0,Animator.StringToHash("Base Layer."+tag)))
            {
                Hide();
                return false;
            }
            animator.transform.position=position;
            renderer.enabled=true;
            renderer.color=tint;
            animator.speed=speed;
            if(tag!=playing){animator.Play(tag,0,0);playing=tag;}
            return true;
        }
    }
}
