using UnityEngine;
using UnityEngine.UI;

namespace Frontier
{
    [RequireComponent(typeof(RawImage))]
    public sealed class FieldStrip : MonoBehaviour
    {
        private RawImage sprite;
        private int cells,last=-1;
        private float seconds,start;
        private bool repeat;
        public void Play(int count,float duration,bool loop=false)
        {
            sprite=GetComponent<RawImage>();cells=count;seconds=duration;repeat=loop;start=Time.unscaledTime;last=-1;Update();
        }
        private void Update()
        {
            if(cells<1)return;
            int f=Mathf.FloorToInt((Time.unscaledTime-start)*cells/seconds);
            if(!repeat && f>=cells){Destroy(gameObject);return;}
            f%=cells;if(f==last)return;last=f;sprite.uvRect=new Rect(f/(float)cells,0,1f/cells,1);
        }
    }
}
