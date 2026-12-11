using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Frontier.CorpsDesk;

namespace Frontier
{
    public sealed partial class FrontierGame
    {
        private sealed class Chit
        {
            public RectTransform root,bar;
            public RawImage art;
            public CanvasGroup group;
        }
        private readonly Dictionary<int,Chit> chits=new Dictionary<int,Chit>();
        private readonly List<RawImage> standards=new List<RawImage>();
        private readonly List<Text> siteLabels=new List<Text>();
        private RectTransform surface;
        private Text objectiveStatus,actionStatus,fieldReport;
        private HexOrders ordersGrid;
        private bool targeting;
        public bool IsAnimating {get;private set;}
        private Vector2 Anchor(Vector2Int cell){var p=Map.Points[cell];return new Vector2(p.x,-p.y);}

        private void DrawChit(Counter u)
        {
            var p=Map.Points[u.cell];var c=new Chit();
            if(Battle.Conquest!=null && Battle.At(u.cell,!u.airborne)!=null)
                p+=u.airborne?new Vector2(-Map.HalfWidth*.46f,-Map.HalfHeight*.29f):new Vector2(Map.HalfWidth*.16f,Map.HalfHeight*.42f);
            c.root=Rect(surface,"Counter "+u.id,p.x,p.y,0,0);
            c.group=c.root.gameObject.AddComponent<CanvasGroup>();c.group.blocksRaycasts=false;
            c.art=ui.Pic(c.root,u.enemy?u.Type.hostile:u.Type.art,0,0,1,1);SetPose(c,u,u.facing);
            if(u.EmptyVehicle)c.art.color=new Color(.80f,.80f,.76f);
            else if(u.fired&&!u.enemy)c.art.color=new Color(.69f,.73f,.7f,1);
            float width=Map.HalfWidth*1.10f,top=Map.HalfHeight*.34f;
            ui.Fill(c.root,"Frame",-width/2,top,width,8,Ink);
            c.bar=ui.Fill(c.root,"Durability",-width/2+1,top+1,(width-2)*u.hp/u.max,6,u.enemy?Red:Blue).rectTransform;
            if(u==selected)ui.Fill(c.root,"Selected",-6,top+10,12,3,Gold);
            string status=u.shield>0?"盾"+u.shield:u.mark>0?"标记":u.slow>0?"压制":"";
            if(status.Length>0)
            {
                var tag=ui.Fill(c.root,"Status",width*.15f,-Map.HalfHeight*.68f,37,20,Ink).rectTransform;
                ui.Text(tag,status,0,0,37,20,13,u.shield>0?Blue:Gold,TextAnchor.MiddleCenter);
            }
            chits[u.id]=c;
        }
        private void SetPose(Chit c,Counter unit,int facing)
        {
            string key=unit.enemy?unit.Type.hostile:unit.Type.art;
            if(unit.EmptyVehicle && unit.Type.aircraft)key="Field/ConquestFighterEmpty";
            string poseKey=key.StartsWith("Field/",StringComparison.Ordinal)?key:"Field/"+key;
            var t=ui.Texture(poseKey+Mathf.Abs(facing));
            if(!t)t=ui.Texture(key);if(!t)return;
            float s=Mathf.Min(Map.HalfWidth*1.86f/t.width,Map.HalfHeight*1.78f/t.height);
            float w=t.width*s,h=t.height*s;c.art.texture=t;c.art.rectTransform.sizeDelta=new Vector2(w,h);
            c.art.rectTransform.anchoredPosition=new Vector2(-w/2,h*.74f);
            c.art.uvRect=facing<0?new Rect(1,0,-1,1):new Rect(0,0,1,1);
        }
        private string Owner(int i)=>Battle.SiteOwner(i)<0?"中立":Battle.Flags[i]?"我控":"敌控";
        private string FlagArt(int i)=>Battle.SiteOwner(i)<0?"DepotFlag":Battle.Flags[i]?"FriendlyFlag":"HostileFlag";
        private string SiteCount(int site)
        {
            var strength=Battle.DistrictStrength(site);
            return $"我 {strength.friendly} · 敌 {strength.enemy}";
        }
        private string SiteLabel(int site)=>Battle.Order.flags[site].name+" · "+Owner(site)+"\n"+SiteCount(site);
        private string Progress()
        {
            if(Battle.Conquest!=null)return ConquestProgress();
            if(Battle.Order.mode=="hold")return "驻守 "+(Battle.State==BattleState.Won?Battle.Order.limit:Battle.Round-1)+" / "+Battle.Order.limit+" 轮";
            if(Battle.Order.mode=="escort")
            {
                var truck=Battle.Units.First(u=>u.IsConvoy);
                return "车队耐久 "+truck.hp+"/"+truck.max+"   ·   距终点 "+Engagement.Distance(truck.cell,Battle.Order.flags[0].Cell)+" 格";
            }
            if(Battle.Flags.Length==1)return SiteCount(0)+"     "+Owner(0);
            return "据点控制  "+Battle.Flags.Count(v=>v)+" / "+Battle.Flags.Length;
        }
        private void DrawStandards()
        {
            standards.Clear();siteLabels.Clear();
            for(int i=0;i<Battle.Flags.Length;i++)
            {
                var f=Battle.Order.flags[i];var p=Map.Points[f.Cell];
                float x=p.x+Map.HalfWidth*.34f,y=p.y-Map.HalfHeight*1.24f;
                ui.Fill(surface,"Flagstaff",x,y,3,Map.HalfHeight*1.46f,new Color32(55,48,32,255));
                var flag=ui.Pic(surface,"Field/"+FlagArt(i),x+2,y-3,39,26);
                flag.name="Standard "+i;flag.gameObject.AddComponent<FieldStrip>().Play(8,.94f,true);standards.Add(flag);
                float labelY=y-43;
                var label=ui.Fill(surface,"Objective "+f.name,p.x-61,Mathf.Max(0,labelY),124,41,Ink).rectTransform;
                siteLabels.Add(ui.Text(label,SiteLabel(i),0,0,124,41,15,Battle.Flags[i]?Blue:Gold,TextAnchor.MiddleCenter));
                if(Battle.Conquest!=null && mapPick==MapPick.None)
                {
                    int site=i;
                    ui.Hit(Rect(flag.rectTransform,"ConquestFlag"+site,0,0,39,26),()=>InspectMapFlag(site));
                }
            }
        }
        private IEnumerator Tween(float duration,Action<float> draw)
        {
            for(float elapsed=0;elapsed<duration;elapsed+=Time.unscaledDeltaTime)
            {draw(Mathf.Clamp01(elapsed/duration));yield return null;}
            draw(1);
        }
        private RawImage Burst(string name,Vector2 p,float size,int frames,float time)
        {
            var fx=ui.Pic(surface,"Field/"+name,p.x-size/2,p.y-size/2,size,size);
            fx.gameObject.AddComponent<FieldStrip>().Play(frames,time);
            return fx;
        }
        private Text Bulletin(string name,string text,Color accent)
        {
            var card=ui.Pic(surface,"IronPanel",(Battlefield.Width-480)/2,8,480,44).rectTransform;
            card.name=name;
            ui.Fill(card,"Edge",0,0,5,44,accent);
            return ui.Text(card,text,10,0,460,44,22,accent,TextAnchor.MiddleCenter);
        }
        private void TurnRibbon(bool enemy)
        {
            var title=Bulletin("Turn change",(enemy?"敌方行动":"我方行动")+"    /    第 "+Battle.Round+" 回合",enemy?Red:Gold);
            Destroy(title.transform.parent.gameObject,.75f);
        }
        private IEnumerator AnimateOrders(FieldBeat[] events)
        {
            if(events.Length!=0)
            {
                ordersGrid.Reachable.Clear();ordersGrid.Selected=null;ordersGrid.SkillAim=false;ordersGrid.SetVerticesDirty();
                foreach(var b in ui.Root.GetComponentsInChildren<Button>())if(b.isActiveAndEnabled)b.interactable=false;
                if(actionStatus)actionStatus.text="行动执行中";
            }
            float speed=events.Length>0&&events[0].actor.enemy?tempo:1;
            foreach(var e in events)
            {
                bool rendered=chits.TryGetValue(e.actor.id,out var actor);
                if(!rendered && (e.kind==BeatKind.Move || e.kind==BeatKind.Attack))continue;
                if(e.kind==BeatKind.Move)
                {
                    fieldReport.text=e.actor.Name+" 正在行军。";Sound(e.actor.Type.moveClip);
                    for(int j=1;j<e.route.Count;j++)
                    {
                        var a=Anchor(e.route[j-1]);var b=Anchor(e.route[j]);
                        SetPose(actor,e.actor,Engagement.Heading(e.route[j-1],e.route[j]));
                        yield return Tween(.17f/speed,t=>actor.root.anchoredPosition=Vector2.Lerp(a,b,t)+Vector2.up*(1.4f*Mathf.Sin(t*Mathf.PI)));
                    }
                }
                else if(e.kind==BeatKind.Attack && chits.TryGetValue(e.target.id,out var victim))
                {
                    fieldReport.text=e.actor.Name+" 攻击"+e.target.Name+"。";
                    Vector2 a=Map.Points[e.from],b=Map.Points[e.to],dir=(b-a).normalized;
                    var home=actor.root.anchoredPosition;var kick=new Vector2(-dir.x,dir.y)*7;
                    SetPose(actor,e.actor,Engagement.Heading(e.from,e.to));Sound("act_art");
                    var flash=Burst("Flash",a+dir*24,54,4,.18f/speed);
                    flash.rectTransform.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
                    var shell=ui.Fill(surface,"Shot",a.x,a.y,10,4,Gold).rectTransform;shell.localRotation=flash.rectTransform.localRotation;
                    yield return Tween(.24f/speed,t=>{
                        var at=Vector2.Lerp(a+dir*17,b,t);
                        if(e.actor.Type.range>1)at.y-=Mathf.Sin(t*Mathf.PI)*26;
                        shell.anchoredPosition=new Vector2(at.x,-at.y);actor.root.anchoredPosition=home+kick*Mathf.Sin(t*Mathf.PI);
                    });
                    Destroy(shell.gameObject);Burst("Impact",b,70,13,.43f/speed);
                    victim.bar.sizeDelta=new Vector2((Map.HalfWidth*1.10f-2)*e.remaining/e.target.max,6);
                    var hit=ui.Text(surface,"−"+e.lostHp+(e.lostShield>0?"  盾 −"+e.lostShield:""),b.x-78,b.y-66,156,45,27,Gold,TextAnchor.MiddleCenter);
                    hit.gameObject.AddComponent<Outline>().effectColor=Ink;var pos=hit.rectTransform.anchoredPosition;
                    var normal=victim.art.color;
                    yield return Tween(.32f/speed,t=>{victim.art.color=Color.Lerp(new Color(1,.43f,.28f),normal,t);hit.rectTransform.anchoredPosition=pos+Vector2.up*(t*17);});
                    Destroy(hit.gameObject);
                    if(e.remaining==0){Burst("Burn",b,68,9,.40f/speed);yield return Tween(.34f/speed,t=>victim.group.alpha=1-t);}
                }
                else if(e.kind==BeatKind.Capture)
                {
                    int i=e.site;var f=standards[i];var top=f.rectTransform.anchoredPosition;
                    var dispatch=Bulletin("Capture dispatch",e.caption+"   /   "+Progress(),Battle.Flags[i]?Gold:Red);
                    fieldReport.text=e.caption;Sound("occ_bulid");
                    yield return Tween(.17f/speed,t=>f.rectTransform.anchoredPosition=top+Vector2.down*(24*t));
                    f.texture=ui.Texture("Field/"+FlagArt(i));siteLabels[i].text=SiteLabel(i);
                    siteLabels[i].color=Battle.Flags[i]?Blue:Gold;objectiveStatus.text=Progress();ordersGrid.Owners[i]=Battle.Flags[i];ordersGrid.SetVerticesDirty();
                    yield return Tween(.47f/speed,t=>f.rectTransform.anchoredPosition=top+Vector2.down*(24*(1-t)));
                    yield return new WaitForSecondsRealtime(.38f/speed);Destroy(dispatch.transform.parent.gameObject);
                }
                else if(e.kind==BeatKind.Skill)
                {
                    fieldReport.text=e.actor.Name+" 施放「"+e.caption+"」。";var at=Map.Points[e.target.cell];var card=Bulletin("Skill dispatch",e.actor.Name+"  /  "+e.caption+(e.lostHp<0?"    耐久 +"+(-e.lostHp):""),e.actor.enemy?Red:Blue);
                    if(chits.TryGetValue(e.target.id,out var target) && e.lostHp<0)
                        target.bar.sizeDelta=new Vector2((Map.HalfWidth*1.10f-2)*e.remaining/e.target.max,6);
                    if(!string.IsNullOrEmpty(e.fx))Burst(e.fx,at,Map.HalfWidth*2.55f,8,.52f/speed);
                    yield return new WaitForSecondsRealtime(.55f/speed);
                    Destroy(card.transform.parent.gameObject);
                }
            }
        }
    }
}
