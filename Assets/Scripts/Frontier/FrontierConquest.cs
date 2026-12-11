using System;
using System.Linq;
using UnityEngine;
using static Frontier.CorpsDesk;

namespace Frontier
{
    public sealed partial class FrontierGame
    {
        private enum MapPick { None,Deploy,Exit }
        private MapPick mapPick;
        private bool airLayer;
        private int reinforceKind;
        private Vector2Int? mapFocus;

        private void ConquestBriefing()
        {
            var saved=ConquestSave.Load();
            Frame(Page.ConquestBrief);Header("作战命令   /   大战场征服",false);
            var paper=ui.Pic(ui.Root,"DispatchPaper",155,115,1110,582).rectTransform;
            ui.Pic(paper,"DispatchPhoto4",33,40,430,246);
            ui.Heading(paper,"河湾前线",495,38,560,72,48,Print);
            ui.Text(paper,"争夺三处据点。双方行动后，少旗的一方按旗数差损失兵力票。",498,129,550,100,25,Print);
            string lineup=saved==null?"出战编制    "+string.Join("   ·   ",Corps.roster.Where(p=>p.deployed).Select(p=>p.Type.name)):
                "已存战场    我方现存 "+saved.counters.Count(u=>!u.enemy && u.facility<0 && u.hp>0)+" 支部队";
            ui.Text(paper,lineup,35,307,1015,48,24,Print);
            ui.Text(paper,"战场指令可从营地或安全据点增援步兵。步兵抵达空坦克旁或本方机场登机格，即可接管载具。",35,376,1010,75,23,Print);
            ui.Button(paper,"ConquestStart",saved==null?"部署出战":saved.winner<0?"继续第 "+saved.round+" 回合":"查看战斗详报",
                643,487,411,61,()=>OpenRiverbend(saved),true);
            if(saved!=null)ui.Link(paper,"ConquestRestart","重新演习",323,487,221,61,()=>Confirm("重新开始征服演习","将按当前战团编制重新部署。","重新开始",()=>OpenRiverbend(null)));
            ui.Link(paper,"BackStaff","返回司令部",33,487,220,61,Staff);
        }

        private void OpenRiverbend(ConquestCheckpoint saved)
        {
            CreateField(ConquestMap.Instance.Operation(),-1);
            if(saved!=null)Battle.RestoreConquest(saved);
            BeginField();
        }
        private string ConquestProgress()
        {
            var s=Battle.Conquest;
            string Ticket(int side)=>s.lastStand[side]?"决战":s.tickets[side]+" 票";
            int gap=s.owners.Count(v=>v==0)-s.owners.Count(v=>v==1);
            return "我 "+Ticket(0)+"   敌 "+Ticket(1)+"   /   "+(gap==0?"轮末平手":(gap>0?"敌":"我")+"预计 −"+Math.Abs(gap));
        }

        private void InspectMapFlag(int site)
        {
            if(IsAnimating||modal!=null||Battle.State!=BattleState.Player)return;
            mapFocus=Battle.Order.flags[site].Cell;
            selected=null;targeting=false;airLayer=false;mapPick=MapPick.None;
            fieldHint=DescribeMapCell(mapFocus.Value);DrawField();
        }
        private string DescribeMapCell(Vector2Int cell)
        {
            var pieces=new System.Collections.Generic.List<string>();
            int site=Battle.DistrictAt(cell);
            if(site>=0)
            {
                string birth=Battle.Contested(site)?"争夺中 · 暂停出生":Battle.SiteOwner(site)!=0?"无我方出生权":
                    Battle.CanSpawnZone(site)?"可前线部署":"下个己方回合可用";
                pieces.Add(Battle.Order.flags[site].name+" · "+Owner(site)+"   "+SiteCount(site)+"   "+birth);
            }
            var map=Battle.ConquestLayout;
            int facility=Array.FindIndex(map.facilities,f=>f.pad==cell||f.entry==cell);
            if(facility>=0)
            {
                var f=map.facilities[facility];int timer=Battle.Conquest.facilityTimers[facility];
                var asset=Battle.Units.Find(u=>u.OnField&&u.facility==facility);
                pieces.Add(f.name+" · "+(asset!=null?asset.Name+"在场":timer>0?"补充还需 "+timer+" 轮":
                    f.zone>=0&&(Battle.Contested(f.zone)||Battle.SiteOwner(f.zone)<0)?"等待控制稳定":"等待空位"));
            }
            var unit=Battle.At(cell,airLayer);
            if(unit!=null)pieces.Add(unit.Name+" "+unit.hp+"/"+unit.max+(unit.EmptyVehicle?" · 空驾驶席":unit.driverId>=0?" · 驾驶员 "+unit.driverId:""));
            if(map.HomeAt(cell)>=0)pieces.Add(map.HomeAt(cell)==0?"我方大本营":"敌方大本营");
            return pieces.Count>0?string.Join("   /   ",pieces):"请选择可达格或战场指令。";
        }
        private void DrawMapFacilities()
        {
            var map=Battle.ConquestLayout;
            void Marker(Vector2Int cell,string title,string art)
            {
                var p=Map.Points[cell];float size=Map.HalfWidth*1.28f;
                if(art!=null)ui.Pic(surface,art,p.x-size*.70f,p.y-size*1.07f,size,size,true);
                var tag=ui.Fill(surface,title,p.x-32,p.y+Map.HalfHeight*.52f,64,20,Ink).rectTransform;
                ui.Text(tag,title,0,0,64,20,15,White,TextAnchor.MiddleCenter);
            }
            for(int side=0;side<map.homes.Length;side++)Marker(map.homes[side][0],side==0?"西营地":"东营地","Bunker");
            foreach(var f in map.facilities)Marker(f.kind==VehicleKind.Fighter?f.entry:f.pad,f.kind==VehicleKind.Fighter?"登机格":"车场",f.kind==VehicleKind.Fighter?"Bunker":null);
        }
    }
}
