using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Frontier
{
    public sealed class CorpsDesk
    {
        public static readonly Color Ink=new Color32(27,32,29,255), Panel=new Color32(45,52,46,255),
            White=new Color32(249,240,219,255), Sub=new Color32(201,202,183,255), Gold=new Color32(233,196,134,255),
            Blue=new Color32(70,174,208,255), Red=new Color32(216,105,78,255);
        public static readonly Color Print=new Color32(53,48,39,255), Rust=new Color32(125,49,32,255);
        public readonly RectTransform Root;
        private readonly RawImage backdrop;
        private readonly Font font=Resources.Load<Font>("CorpsArt/FieldSans");
        private readonly Font numbers=Resources.Load<Font>("CorpsArt/FieldNumbers");
        private readonly Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>();
        public CorpsDesk(Transform parent)
        {
            var ui=new GameObject("Field desk",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            ui.transform.SetParent(parent,false);ui.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=ui.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1440,810);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            backdrop=Rect(ui.transform,"Surround",0,0,1440,810).gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget=false;
            var cover=backdrop.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;cover.aspectRatio=16f/9;
            backdrop.rectTransform.pivot=new Vector2(.5f,.5f);
            Root=Rect(ui.transform,"Frontier desk",0,0,1440,810);
            Root.anchorMin=Root.anchorMax=Root.pivot=new Vector2(.5f,.5f);Root.anchoredPosition=Vector2.zero;
            if(!EventSystem.current){var ev=new GameObject("Orders input",typeof(EventSystem),typeof(StandaloneInputModule));ev.transform.SetParent(parent,false);}
        }
        public static RectTransform Rect(Transform parent,string id,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(id,typeof(RectTransform)).transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        public static void Clear(Transform parent)
        {
            for(int i=parent.childCount-1;i>=0;i--){var o=parent.GetChild(i).gameObject;o.SetActive(false);UnityEngine.Object.Destroy(o);}
        }
        public Image Fill(Transform p,string id,float x,float y,float w,float h,Color color)
        {
            var im=Rect(p,id,x,y,w,h).gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return im;
        }
        public Text Text(Transform p,string value,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft,bool numeric=false)
        {
            var t=Rect(p,value,x,y,w,h).gameObject.AddComponent<Text>();t.font=numeric?numbers:font;t.fontSize=size;
            t.text=value;t.color=color;t.alignment=align;t.raycastTarget=false;t.supportRichText=false;return t;
        }
        public Texture2D Texture(string key)
        {
            if(!images.TryGetValue(key,out var texture))images[key]=texture=Resources.Load<Texture2D>("CorpsArt/"+key);
            return texture;
        }
        public void Backdrop(string key,Color tint)
        {
            backdrop.texture=Texture(key);backdrop.color=tint;
        }
        public RawImage Pic(Transform p,string key,float x,float y,float w,float h,bool fit=false)
        {
            var texture=Texture(key);
            if(fit && texture){float s=Mathf.Min(w/texture.width,h/texture.height);float nw=texture.width*s,nh=texture.height*s;x+=(w-nw)/2;y+=(h-nh)/2;w=nw;h=nh;}
            var im=Rect(p,key,x,y,w,h).gameObject.AddComponent<RawImage>();im.texture=texture;im.raycastTarget=false;
            return im;
        }
        public Text Heading(Transform p,string value,float x,float y,float w,float h,int size,Color color)
        {
            var text=Text(p,value,x,y,w,h,size,color);
            text.fontStyle=FontStyle.Bold;
            return text;
        }
        public Button Hit(RectTransform rect,Action action,bool enabled=true)
        {
            var hit=rect.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var b=rect.gameObject.AddComponent<Button>();b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.targetGraphic=hit;b.interactable=enabled;b.onClick.AddListener(()=>action());return b;
        }
        public Button Button(Transform p,string id,string caption,float x,float y,float w,float h,Action action,bool primary=false,bool enabled=true)
        {
            var rt=Rect(p,id,x,y,w,h);var bg=Pic(rt,primary&&enabled?"CommandButton":"IronPanel",0,0,w,h);
            var b=Hit(rt,action,enabled);b.targetGraphic=bg;
            Text(rt,caption,3,0,w-6,h,21,enabled?White:Sub,TextAnchor.MiddleCenter);return b;
        }
        public Button Link(Transform p,string id,string caption,float x,float y,float w,float h,Action action)
        {
            var rt=Rect(p,id,x,y,w,h);
            var b=Hit(rt,action);
            var target=Text(rt,caption,0,0,w,h,21,White,TextAnchor.MiddleCenter);
            b.targetGraphic=target;
            return b;
        }
    }
}
