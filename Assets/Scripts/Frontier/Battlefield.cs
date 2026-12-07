using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Frontier
{
    public sealed class Battlefield : IDisposable
    {
        public const int Width=1010,Height=598;
        public readonly Dictionary<Vector2Int,Land> Tiles=new Dictionary<Vector2Int,Land>();
        public readonly Dictionary<Vector2Int,Vector2> Points=new Dictionary<Vector2Int,Vector2>();
        public readonly RenderTexture Picture;
        public readonly float HalfWidth,HalfHeight;
        private readonly GameObject root;
        private readonly Camera camera;
        private bool disposed;
        public Battlefield(Operation op)
        {
            root=new GameObject("Campaign terrain • "+op.map);
            var source=Resources.Load<GameObject>("Battlefields/"+op.map);
            if(!source)throw new InvalidOperationException("找不到关卡地图 "+op.map);
            var map=UnityEngine.Object.Instantiate(source,root.transform);
            var layers=map.GetComponentsInChildren<Tilemap>(true).ToDictionary(t=>t.name.ToLowerInvariant());
            var ground=layers["ground"];
            foreach(var r in map.GetComponentsInChildren<TilemapRenderer>(true))r.sortingLayerID=0;
            var obj=new GameObject("Terrain camera",typeof(Camera));obj.transform.SetParent(root.transform,false);
            camera=obj.GetComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color32(91,107,78,255);camera.transform.rotation=Quaternion.Euler(90,0,0);camera.farClipPlane=150;
            Picture=new RenderTexture(Width,Height,16,RenderTextureFormat.ARGB32){name="Operation tilemap"};
            Picture.Create();camera.targetTexture=Picture;camera.aspect=Width/(float)Height;
            var world=new Dictionary<Vector2Int,Vector3>();
            bool Has(string key,Vector3Int cell)=>layers.TryGetValue(key,out var t)&&t.HasTile(cell);
            for(int y=op.y;y<op.y+op.height;y++)for(int x=op.x;x<op.x+op.width;x++)
            {
                var c=new Vector3Int(x,y,0);if(!ground.HasTile(c))continue;
                var p=new Vector2Int(x,y);
                Tiles[p]=Has("bridge",c)?Land.Road:Has("sea",c)||Has("water",c)?Land.Water:Has("road",c)?Land.Road:
                    Has("hill",c)||Has("forest",c)||Has("mountain_1",c)||Has("wood",c)?Land.Rough:Land.Plain;
                world[p]=ground.GetCellCenterWorld(c);
            }
            if(world.Count==0)throw new InvalidOperationException("地图区域为空 "+op.map);
            var min=world.Values.First();var max=min;
            foreach(var v in world.Values){min=Vector3.Min(min,v);max=Vector3.Max(max,v);}
            var mid=(min+max)*.5f;camera.transform.position=new Vector3(mid.x,mid.y+45,mid.z);
            float dx=Mathf.Abs(ground.GetCellCenterWorld(Vector3Int.right).x-ground.GetCellCenterWorld(Vector3Int.zero).x);
            float dz=Mathf.Abs(ground.GetCellCenterWorld(Vector3Int.up).z-ground.GetCellCenterWorld(Vector3Int.zero).z);
            camera.orthographicSize=Mathf.Max((max.z-min.z)*.5f+dz*1.22f,((max.x-min.x)*.5f+dx*.8f)/camera.aspect);
            float px=Height/(camera.orthographicSize*2);
            HalfWidth=dx*.5f*px;HalfHeight=dz*2f/3f*px;
            foreach(var pair in world){var v=camera.WorldToViewportPoint(pair.Value);Points[pair.Key]=new Vector2(v.x*Width,(1-v.y)*Height);}
            camera.Render();camera.enabled=false;
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            if(camera)camera.targetTexture=null;
            if(Picture){Picture.Release();UnityEngine.Object.Destroy(Picture);}
            if(root)UnityEngine.Object.Destroy(root);
        }
    }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HexOrders : MaskableGraphic,IPointerClickHandler
    {
        public Battlefield Map;
        public Engagement Battle;
        public Counter Selected;
        public Action<Vector2Int> OnPick;
        public bool SkillAim;
        public bool[] Owners;
        public HashSet<Vector2Int> Reachable=new HashSet<Vector2Int>();
        private static readonly Vector2[] Ring={new Vector2(0,1),new Vector2(1,.5f),new Vector2(1,-.5f),new Vector2(0,-1),new Vector2(-1,-.5f),new Vector2(-1,.5f)};
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();if(Map==null || Battle==null)return;
            foreach(var kv in Map.Points)
            {
                var unit=Battle.At(kv.Key);
                bool here=Selected!=null&&Selected.cell==kv.Key;
                bool target=Selected!=null&&(SkillAim?Battle.CanCast(Selected,unit):Battle.CanFire(Selected,unit));
                int goal=Array.FindIndex(Battle.Order.flags,f=>f.Cell==kv.Key);
                bool reach=Reachable.Contains(kv.Key);
                Color edge=here?CorpsDesk.Gold:target?(SkillAim?CorpsDesk.Gold:CorpsDesk.Red):goal>=0?(Owners[goal]?CorpsDesk.Blue:Battle.Order.mode=="escort"?CorpsDesk.Gold:CorpsDesk.Red):reach?new Color32(144,244,231,255):new Color32(38,48,38,110);
                Vector2 c=new Vector2(kv.Value.x,-kv.Value.y);int start=vh.currentVertCount;
                Color fill=edge;fill.a=here?.30f:target?.29f:goal>=0?.28f:reach?.23f:.025f;
                vh.AddVert(c,fill,Vector2.zero);
                for(int i=0;i<6;i++)vh.AddVert(c+Vertex(i),fill,Vector2.zero);
                for(int i=0;i<6;i++)
                {
                    vh.AddTriangle(start,start+1+i,start+1+(i+1)%6);
                    Vector2 a=c+Vertex(i),b=c+Vertex((i+1)%6),d=(b-a).normalized;
                    Vector2 n=new Vector2(-d.y,d.x)*(here||target||goal>=0?1.9f:reach?1:.50f);int j=vh.currentVertCount;
                    vh.AddVert(a-n,edge,Vector2.zero);vh.AddVert(a+n,edge,Vector2.zero);
                    vh.AddVert(b+n,edge,Vector2.zero);vh.AddVert(b-n,edge,Vector2.zero);
                    vh.AddTriangle(j,j+1,j+2);vh.AddTriangle(j,j+2,j+3);
                }
            }
        }
        private Vector2 Vertex(int i)=>Vector2.Scale(Ring[i],new Vector2(Map.HalfWidth,Map.HalfHeight));
        public void OnPointerClick(PointerEventData data)
        {
            if(Map==null||!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,data.position,data.pressEventCamera,out var pos))return;
            pos.y=-pos.y;
            foreach(var p in Map.Points)
            {
                float x=Mathf.Abs(pos.x-p.Value.x)/Map.HalfWidth,y=Mathf.Abs(pos.y-p.Value.y)/Map.HalfHeight;
                if(x<=1&&y<=1-.5f*x){OnPick?.Invoke(p.Key);return;}
            }
        }
    }
}
