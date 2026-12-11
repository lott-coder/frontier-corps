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
        private string fieldHint="";

        private void StartBattle()=>OpenOperation(false);
        private void OpenOperation(bool resume)
        {
            if(inspected>Corps.completed || inspected>=Orders.Length)return;
            FinishOpenOperation(resume);
        }
        private void FinishOpenOperation(bool resume)
        {
            CreateField(Orders[inspected],inspected);
            if(resume&&!Battle.Restore(Corps.sortie))
            {
                Corps.sortie=null;CorpsSave.Write(Corps);ReleaseField();
                inspected=Mathf.Min(Corps.completed,Orders.Length-1);notice="战场记录不适用于当前地图，已返回出击前的战团。";Staff();return;
            }
            BeginField();
        }
        private void CreateField(Operation order,int stage)
        {
            ReleaseField();
            Map=new Battlefield(order);
            Battle=new Engagement(order,stage,Corps,Map.Tiles);
        }
        private void BeginField()
        {
            mapPick=MapPick.None;airLayer=false;mapFocus=null;
            targeting=false;IsAnimating=false;
            selected=null;fieldHint="";Sound("level_start");
            if(Battle.State==BattleState.Won||Battle.State==BattleState.Lost){CommitFieldState();FinishView();return;}
            SaveSortie();
            if(Battle.State==BattleState.Enemy)StartCoroutine(EnemyTurn());else {DrawField();TurnRibbon(false);}
        }
        private void SaveSortie()
        {
            if(Battle.Conquest!=null){ConquestSave.Write(Battle);return;}
            Corps.sortie=BattleJournal.Capture(Battle);CorpsSave.Write(Corps);
        }
        private void DrawField()
        {
            Frame(Page.Field);
            var r=ui.Root;
            actionStatus=null;
            bool player=Battle.State==BattleState.Player;
            var top=ui.Pic(r,"IronPanel",0,0,1440,72).rectTransform;
            ui.Pic(top,"CorpsSeal",22,9,54,54,true);
            ui.Text(top,Battle.Order.title,90,8,215,54,31,White);
            ui.Fill(top,"Rule",315,14,1,44,Gold);
            ui.Text(top,Battle.Order.Objective,335,6,380,32,22,White);
            objectiveStatus=ui.Text(top,Progress(),336,38,381,25,17,Sub);
            ui.Text(top,player?"我方回合":"敌方回合",753,13,119,45,22,player?Gold:Red);
            ui.Text(top,Battle.Conquest!=null?Battle.Round.ToString("00"):Battle.Round.ToString("00")+" / "+Battle.Order.limit.ToString("00"),873,9,143,52,31,White,TextAnchor.MiddleLeft,true);
            if(Battle.Conquest!=null)ui.Link(top,"ConquestLayer",airLayer?"空中 ⇄":"地面 ⇄",986,11,120,48,SwitchMapLayer).interactable=player && mapPick==MapPick.None;
            ui.Link(top,"BattleLog","战报",1128,9,104,53,ShowLog).interactable=player;
            ui.Button(top,"FieldMenu","战地菜单",1251,11,159,49,PauseOrders,false,player);

            surface=Rect(r,"Battlefield",0,72,Battlefield.Width,Battlefield.Height);
            var texture=surface.gameObject.AddComponent<RawImage>();texture.texture=Map.Picture;texture.raycastTarget=false;
            var chart=Rect(surface,"Hex orders",0,0,Battlefield.Width,Battlefield.Height).gameObject.AddComponent<HexOrders>();
            ordersGrid=chart;chart.Map=Map;chart.Battle=Battle;chart.Owners=(bool[])Battle.Flags.Clone();chart.Selected=selected;chart.OnPick=SelectCell;chart.SkillAim=targeting;chart.AirLayer=airLayer;
            if(mapPick!=MapPick.None)
            {
                chart.Selected=null;
                chart.Reachable.UnionWith(Map.Points.Keys.Where(CanPickMapCell));
            }
            else if(selected!=null&&!targeting && selected.airborne==airLayer)chart.Reachable.UnionWith(Battle.Reach(selected).Keys);
            chart.SetVerticesDirty();
            for(int i=0;i<Battle.Order.flags.Length;i++)
            {
                var goal=Battle.Order.flags[i];var p=Map.Points[goal.Cell];
                float size=Map.HalfWidth*1.62f;
                ui.Pic(surface,Battle.Order.mode=="hold"?"Bunker":i==0?"Village":"City",p.x-size*.86f,p.y-size*1.16f,size,size,true);
            }
            if(Battle.Conquest!=null)DrawMapFacilities();
            chits.Clear();foreach(var u in Battle.Units.Where(c=>c.OnField).OrderBy(c=>c.airborne).ThenBy(c=>Map.Points[c.cell].y))DrawChit(u);
            DrawStandards();
            float dockY=72+Battlefield.Height;
            var dock=ui.Pic(r,"IronPanel",0,dockY,1440,810-dockY).rectTransform;
            var next=ui.Button(dock,"EndTurn",player?"结束回合":"敌方行动中",1200,19,210,65,EndTurn,true,player);
            ui.Pic(next.transform,"NextTurn",10,18,26,26,true);
            if(Battle.Conquest!=null)ui.Link(dock,"ConquestActions",mapPick==MapPick.None?"战场指令":"取消选格",999,72,176,34,
                ()=>{if(mapPick==MapPick.None)MapOrders();else CancelMapOrder();}).interactable=player;
            string report=fieldHint.Length>0?fieldHint:Battle.Report;
            if(player && selected!=null)
            {
                var u=selected;
                var unit=Rect(dock,"Unit orders",0,0,839,90);
                ui.Fill(unit,"Unit stripe",0,0,7,108,Blue);
                ui.Pic(unit,u.Type.art,17,4,97,67,true);
                ui.Text(unit,u.Name,128,2,203,37,26,White);
                ui.Text(unit,"耐久 "+u.hp+"/"+u.max+"   甲 "+u.Armor,129,39,211,30,18,Sub);
                string state=targeting?"选择高亮目标":u.fired?"本回合已行动":u.fresh?"增援 · 下回合可攻击":u.moved?"已移动":"可移动";
                actionStatus=ui.Text(unit,state,354,4,240,40,22,Gold);
                ui.Text(unit,"机动 "+u.Mobility+"   攻击 "+(u.Type.power+u.rank)+"   射程 "+u.Type.range,354,39,272,30,18,Sub);
                if(u.Skill!=null)
                {
                    int cd=Mathf.Max(0,u.readyRound-Battle.Round);
                    string action=targeting?"取消选目标":u.Skill.name+(cd>0?" · "+cd+" 回合":u.fired?" · 已行动":"");
                    ui.Button(unit,"CastSkill",action,638,12,201,50,SelectSkill,true,Battle.SkillReady(u));
                }
                ui.Link(dock,"InspectUnit","兵种详情",862,12,143,50,InspectFieldUnit);
                ui.Link(dock,"ClearUnit","收起",1022,12,116,50,ClearSelection);
                ui.Fill(dock,"Dispatch rule",24,73,1132,1,new Color32(125,123,100,255));
                fieldReport=ui.Text(dock,report,25,76,Battle.Conquest!=null?960:1151,29,17,Sub);
            }
            else
            {
                ui.Pic(dock,"Advisor",27,3,90,102,true);
                ui.Text(dock,player?"选择我方部队":"敌方行动中",135,8,483,42,26,White);
                fieldReport=ui.Text(dock,report,136,53,Battle.Conquest!=null?842:1034,41,20,Sub);
            }
        }

        private void ClearSelection()
        {
            if(IsAnimating || modal!=null)return;
            selected=null;targeting=false;mapPick=MapPick.None;fieldHint="";DrawField();
        }

        private void InspectFieldUnit()
        {
            if(IsAnimating || selected==null || modal!=null)return;
            var u=selected;
            var veil=ui.Fill(ui.Root,"Field dossier",0,0,1440,810,new Color(0,0,0,.72f));veil.raycastTarget=true;modal=veil.rectTransform;
            var card=ui.Pic(modal,"PaperPanel",353,198,734,407).rectTransform;
            ui.Heading(card,u.Name,35,19,630,51,33,Gold);
            ui.Pic(card,u.Type.art,26,92,211,159,true);
            ui.Text(card,u.Type.role,258,79,440,41,23,White);
            ui.Text(card,u.Type.trait,258,131,440,66,20,Sub);
            if(u.Skill!=null)ui.Text(card,u.Skill.name+"   /   "+u.Skill.Ratings(u.rank)+"\n"+u.Skill.description,258,207,439,104,20,Gold);
            ui.Button(card,"CloseUnit","返回战场",358,328,340,54,Dismiss,true);
        }
        private void SelectSkill()
        {
            if(IsAnimating || modal!=null || !Battle.SkillReady(selected))return;
            mapPick=MapPick.None;
            if(selected.Skill.aim=="self")
            {
                if(Battle.Cast(selected,selected))StartCoroutine(PlayerOrder());
                else{fieldHint="当前状态无法获得该效果。"+selected.Skill.description;DrawField();}
                return;
            }
            mapPick=MapPick.None;targeting=!targeting;fieldHint=targeting?selected.Skill.name+"  /  射程 "+selected.Skill.range+" · "+selected.Skill.Ratings(selected.rank)+"。"+selected.Skill.description:"";
            if(targeting&&!Battle.Units.Any(t=>Battle.CanCast(selected,t)))fieldHint+="  当前射程内无有效目标。";
            DrawField();
        }
        private void SelectCell(Vector2Int cell)
        {
            if(IsAnimating || Battle.State!=BattleState.Player || modal!=null)return;
            if(mapPick!=MapPick.None){PickMapOrder(cell);return;}
            mapFocus=cell;
            var unit=Battle.OrderTarget(cell,airLayer,selected,targeting);fieldHint="";
            if(targeting)
            {
                if(Battle.Cast(selected,unit)){targeting=false;StartCoroutine(PlayerOrder());}
                else {fieldHint="请选择高亮目标；再次点技能按钮可取消。";DrawField();}
                return;
            }
            if(unit!=null&&!unit.enemy&&!unit.EmptyVehicle){selected=unit;fieldHint=unit.Type.trait;Sound("click_select");DrawField();return;}
            if(unit!=null && Battle.Fire(selected,unit) || unit==null&&selected!=null&&selected.airborne==airLayer&&Battle.Move(selected,cell))
            {StartCoroutine(PlayerOrder());return;}
            if(Battle.Conquest!=null){fieldHint=DescribeMapCell(cell);DrawField();return;}
            string enemyRole=unit==null?"":unit.assignedSite<0?"外围巡逻 · ":Battle.Order.mode=="hold"?"据点突击 · ":"区内守备 · ";
            fieldHint=unit!=null?enemyRole+"敌方"+unit.Name+"   耐久 "+unit.hp+"/"+unit.max+"   /   "+unit.Type.trait:
                selected==null?"先点选我方部队。":Map.Tiles[cell]==Land.Water?"河道无法通行，请寻找桥梁。":"此格不在当前部队的可达范围。";
            DrawField();
        }
        private void CommitFieldState()
        {
            if(Battle.Conquest!=null || Battle.State==BattleState.Player||Battle.State==BattleState.Enemy){SaveSortie();return;}
            Corps.sortie=null;Corps.Settle(Battle);CorpsSave.Write(Corps);
        }
        private IEnumerator PlayerOrder()
        {
            IsAnimating=true;CommitFieldState();yield return AnimateOrders(Battle.TakeBeats());FinishView();IsAnimating=false;
        }
        private void EndTurn()
        {
            if(IsAnimating||modal!=null||!Battle.EndPlayer())return;
            targeting=false;mapPick=MapPick.None;airLayer=false;mapFocus=null;SaveSortie();StartCoroutine(EnemyTurn());
        }
        private IEnumerator EnemyTurn()
        {
            IsAnimating=true;selected=null;fieldHint="";DrawField();TurnRibbon(true);
            yield return new WaitForSecondsRealtime(.49f/tempo);
            while(Battle.State==BattleState.Enemy)
            {
                Battle.StepEnemy();CommitFieldState();yield return AnimateOrders(Battle.TakeBeats());
                if(Battle.State==BattleState.Enemy){DrawField();yield return new WaitForSecondsRealtime(.15f/tempo);}
            }
            if(Battle.State==BattleState.Player){selected=null;DrawField();TurnRibbon(false);}
            else FinishView();
            IsAnimating=false;
        }
        private void FinishView()
        {
            if(Battle.State==BattleState.Won||Battle.State==BattleState.Lost)
            {Sound(Battle.State==BattleState.Won?"result_vic":"result_def");Summary();}
            else DrawField();
        }
        private void ShowLog()
        {
            if(IsAnimating||Battle.State!=BattleState.Player)return;
            Dismiss();var shade=ui.Fill(ui.Root,"Battle ledger",0,0,1440,810,new Color(0,0,0,.77f));shade.raycastTarget=true;modal=shade.rectTransform;
            var c=ui.Pic(modal,"PaperPanel",254,101,932,601).rectTransform;
            ui.Text(c,"战地记录   /   "+Battle.Order.title,30,20,864,57,32,Gold);
            string sites=string.Join("     ",Battle.Order.flags.Select((f,i)=>f.name+" · "+Owner(i)+" "+SiteCount(i)));
            ui.Text(c,Progress()+"     "+sites,32,90,862,54,22,White);
            string log=Battle.History.Count==0?"部队已部署，尚无交战或易手记录。":string.Join("\n",Battle.History.Reverse().Take(8));
            ui.Text(c,log,32,159,865,330,21,Sub,TextAnchor.UpperLeft);
            ui.Button(c,"CloseLog","返回战场",532,509,362,58,Dismiss,true);
        }
        private void Summary()
        {
            Frame(Page.Summary);
            Header("参谋处   /   战斗详报",false);
            bool won=Battle.State==BattleState.Won;
            var card=ui.Pic(ui.Root,"DispatchPaper",73,116,1294,551).rectTransform;
            var plate=ui.Pic(card,"IronPanel",36,29,385,492).rectTransform;
            ui.Text(plate,Battle.Order.region,20,10,345,39,22,Gold);
            int illustration=Battle.Conquest==null?Battle.Stage+1:4;
            ui.Pic(plate,"Order"+illustration,33,60,319,259,true);
            ui.Pic(plate,"DispatchPhoto"+illustration,16,335,353,112);
            ui.Text(plate,Battle.Order.title+"   /   行动记录",16,450,353,35,18,White,TextAnchor.MiddleCenter);

            ui.Text(card,(Battle.Conquest!=null?"征服演习":"第 "+(Battle.Stage+1).ToString("00")+" 号行动")+"   /   "+Battle.Order.title,459,29,791,48,26,Print);
            ui.Fill(card,"Ink rule",459,86,780,2,Print);
            string outcome=Battle.Conquest!=null?(won?"征服胜利":"演习失利"):won?(Battle.Replay?"重演完成":Corps.completed==Orders.Length?"远征完成":
                Corps.completed==3?"第一章完成":"作战胜利"):"行动受挫";
            ui.Heading(card,outcome,454,102,617,88,59,Rust);
            ui.Text(card,"第 "+Battle.Round+" 回合",1004,118,231,56,26,Print,TextAnchor.MiddleRight);
            if(Battle.Conquest!=null)
            {
                ui.Text(card,Battle.Report,459,208,778,70,26,Print);
                ui.Text(card,Progress(),459,292,778,68,23,Print);
            }
            else if(won)
            {
                string[] goals={"完成任务",Battle.Order.BonusGoal,"全员归队"};
                bool[] earned={true,Battle.Bonus,Battle.AllReturned};
                for(int i=0;i<goals.Length;i++)
                {
                    int x=459+i*263;
                    ui.Pic(card,earned[i]?"Star":"StarOff",x,211,42,40,true);
                    ui.Text(card,goals[i],x+49,208,210,48,21,Print);
                }
                string pay=Battle.Replay?"重演行动   /   保留战团编制":"首胜军费    +"+Battle.Order.pay;
                ui.Text(card,pay,459,279,778,48,27,Print);
                ui.Text(card,"历史最佳    "+Corps.Record(Battle.Stage).stars+" 星",459,334,777,46,22,Print);
            }
            else
            {
                ui.Text(card,Battle.Report,459,210,778,70,26,Print);
                ui.Text(card,"战团已恢复至出发前的编制。",459,302,778,58,23,Print);
            }
            ui.Fill(card,"Signature rule",459,399,780,1,Print);
            ui.Button(card,"ReturnHQ","返回司令部",459,428,414,67,LeaveBattle,true);
            if(Battle.Conquest!=null)ui.Button(card,"RetryConquest","重新演习",896,428,342,67,()=>OpenRiverbend(null));
            else if(!won)ui.Button(card,"Retry","再次出击",896,428,342,67,StartBattle);
            else ui.Button(card,"ResultRoster","前往整备",896,428,342,67,()=>{
                ReleaseField();inspected=Mathf.Min(Corps.completed,Orders.Length-1);notice="战后编制已登记。";Roster();
            });
            string detail;
            if(Battle.Conquest!=null)detail="演习结束 · 出战编制已归队";
            else if(won)
            {
                var troops=Battle.Units.Where(u=>!u.enemy&&!u.IsConvoy);
                detail=string.Join("       ",troops.Select(u=>{
                    var p=Corps.roster.First(v=>v.id==u.id);
                    return p.CallSign+"   耐久 "+p.hp+"/"+p.MaxHp+(Battle.Replay?"":p.Rank>u.rank?"   晋升 "+p.Rank:"   战功 +"+(u.hp>0?2:1));
                }));
            }
            else detail="战团军费  "+Corps.credits+"       /       在册部队  "+Corps.roster.Count+" 连";
            ui.Text(ui.Root,detail,78,690,1285,63,22,White);
        }
    }
}
