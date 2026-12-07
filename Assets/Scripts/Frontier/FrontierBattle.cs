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
            Map?.Dispose();Map=new Battlefield(Orders[inspected]);
            Battle=new Engagement(Orders[inspected],inspected,Corps,Map.Tiles);
            if(resume&&!Battle.Restore(Corps.sortie))
            {
                Corps.sortie=null;CorpsSave.Write(Corps);ReleaseField();
                inspected=Mathf.Min(Corps.completed,Orders.Length-1);notice="战场记录不适用于当前地图，已返回出击前的战团。";Staff();return;
            }
            targeting=false;IsAnimating=false;
            selected=Battle.Units.First(c=>!c.enemy&&c.hp>0);fieldHint="";Sound("level_start");SaveSortie();
            if(Battle.State==BattleState.Enemy)StartCoroutine(EnemyTurn());else {DrawField();TurnRibbon(false);}
        }
        private void SaveSortie()
        {
            Corps.sortie=BattleJournal.Capture(Battle);CorpsSave.Write(Corps);
        }
        private void DrawField()
        {
            Frame(Page.Field);Header("战役 0"+(Battle.Stage+1)+"   /   "+Battle.Order.title,false);
            var r=ui.Root;actionStatus=null;bool player=Battle.State==BattleState.Player;
            ui.Text(r,(player?"我方行动":"敌方行动")+"     "+Battle.Round+" / "+Battle.Order.limit+" 回合",766,17,445,47,25,player?Gold:Red,TextAnchor.MiddleRight);
            ui.Button(r,"FieldMenu","战地菜单",1252,17,155,49,PauseOrders,false,player);
            var rim=ui.Fill(r,"Tactical board",32,104,Battlefield.Width+6,Battlefield.Height+6,Sub).rectTransform;
            surface=Rect(rim,"Battlefield",3,3,Battlefield.Width,Battlefield.Height);
            var texture=surface.gameObject.AddComponent<RawImage>();texture.texture=Map.Picture;texture.raycastTarget=false;
            var chart=Rect(surface,"Hex orders",0,0,Battlefield.Width,Battlefield.Height).gameObject.AddComponent<HexOrders>();
            ordersGrid=chart;chart.Map=Map;chart.Battle=Battle;chart.Owners=(bool[])Battle.Flags.Clone();chart.Selected=selected;chart.OnPick=SelectCell;chart.SkillAim=targeting;
            if(selected!=null&&!targeting)chart.Reachable.UnionWith(Battle.Reach(selected).Keys);
            chart.SetVerticesDirty();
            for(int i=0;i<Battle.Order.flags.Length;i++)
            {
                var goal=Battle.Order.flags[i];var p=Map.Points[goal.Cell];
                float size=Map.HalfWidth*1.62f;
                ui.Pic(surface,Battle.Order.mode=="hold"?"Bunker":i==0?"Village":"City",p.x-size*.86f,p.y-size*1.16f,size,size,true);
            }
            chits.Clear();foreach(var u in Battle.Units.Where(c=>c.hp>0).OrderBy(c=>Map.Points[c.cell].y))DrawChit(u);
            DrawStandards();
            var c=ui.Pic(r,"PaperPanel",1065,104,343,604).rectTransform;
            ui.Text(c,"行动目标",18,16,310,35,21,Gold);
            ui.Text(c,Battle.Order.Objective,18,54,310,48,27,White);
            objectiveStatus=ui.Text(c,Progress(),18,109,309,46,20,Sub);
            ui.Button(c,"BattleLog","战报",235,14,90,39,ShowLog);
            ui.Fill(c,"Divider",18,166,306,1,Sub);
            if(selected!=null)
            {
                var u=selected;ui.Text(c,"我方  /  "+u.Name,18,175,310,43,26,White);
                ui.Pic(c,u.Type.art,18,224,118,85,true);
                ui.Text(c,"耐久 "+u.hp+"/"+u.max+"   甲 "+u.Armor,146,222,183,34,18,Gold);
                ui.Text(c,"攻击 "+(u.Type.power+u.rank)+"   射程 "+u.Type.range,146,261,182,33,18,Sub);
                ui.Text(c,u.Type.role+"   /   机动 "+u.Mobility,18,316,307,36,21,White);
                ui.Text(c,u.Type.trait,18,354,310,53,18,Sub);
                if(u.Skill!=null)
                {
                    int cd=Mathf.Max(0,u.readyRound-Battle.Round);
                    string action=targeting?"取消选择目标":u.Skill.name+(cd>0?" · 冷却 "+cd:u.fired?" · 已行动":"");
                    ui.Button(c,"CastSkill",action,18,418,306,45,SelectSkill,true,player&&Battle.SkillReady(u));
                }
                string status=targeting?"选择高亮目标":u.IsConvoy?"驾驶至接应点完成交付":u.fired?"本回合已行动":u.moved?"已移动，仍可攻击或施放技能":"可移动并攻击，或使用技能";
                actionStatus=ui.Text(c,status,18,466,308,42,18,Gold);
            }
            var next=ui.Button(c,"EndTurn",player?"结束我方回合":"敌方行动中",18,519,307,63,EndTurn,true,player);
            ui.Pic(next.transform,"NextTurn",12,13,37,36,true);
            fieldReport=ui.Text(r,fieldHint.Length>0?fieldHint:Battle.Report,35,720,1023,67,22,White);
            ui.Text(r,"青格移动   /   红框攻击",1045,730,362,46,18,Sub,TextAnchor.MiddleRight);
        }
        private void SelectSkill()
        {
            if(IsAnimating || modal!=null || !Battle.SkillReady(selected))return;
            if(selected.Skill.aim=="self")
            {
                if(Battle.Cast(selected,selected))StartCoroutine(PlayerOrder());
                else{fieldHint="当前状态无法获得该效果。"+selected.Skill.description;DrawField();}
                return;
            }
            targeting=!targeting;fieldHint=targeting?selected.Skill.name+"  /  射程 "+selected.Skill.range+" · "+selected.Skill.Ratings(selected.rank)+"。"+selected.Skill.description:"";
            if(targeting&&!Battle.Units.Any(t=>Battle.CanCast(selected,t)))fieldHint+="  当前射程内无有效目标。";
            DrawField();
        }
        private void SelectCell(Vector2Int cell)
        {
            if(IsAnimating || Battle.State!=BattleState.Player || modal!=null)return;
            var unit=Battle.At(cell);fieldHint="";
            if(targeting)
            {
                if(Battle.Cast(selected,unit)){targeting=false;StartCoroutine(PlayerOrder());}
                else {fieldHint="请选择高亮目标；再次点技能按钮可取消。";DrawField();}
                return;
            }
            if(unit!=null&&!unit.enemy){selected=unit;Sound("click_select");DrawField();return;}
            if(unit!=null && Battle.Fire(selected,unit) || unit==null&&selected!=null&&Battle.Move(selected,cell))
            {StartCoroutine(PlayerOrder());return;}
            fieldHint=unit!=null?"敌方"+unit.Name+"   耐久 "+unit.hp+"/"+unit.max+"   /   "+unit.Type.trait:
                Map.Tiles[cell]==Land.Water?"河道无法通行，请寻找桥梁。":"此格不在当前部队的可达范围。";
            DrawField();
        }
        private void CommitFieldState()
        {
            if(Battle.State==BattleState.Player||Battle.State==BattleState.Enemy){SaveSortie();return;}
            Corps.sortie=null;Corps.Settle(Battle);CorpsSave.Write(Corps);
        }
        private IEnumerator PlayerOrder()
        {
            IsAnimating=true;CommitFieldState();yield return AnimateOrders(Battle.TakeBeats());FinishView();IsAnimating=false;
        }
        private void EndTurn()
        {
            if(IsAnimating||modal!=null||!Battle.EndPlayer())return;
            targeting=false;SaveSortie();StartCoroutine(EnemyTurn());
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
            if(Battle.State==BattleState.Player){selected=Battle.Units.First(u=>!u.enemy&&u.hp>0);DrawField();TurnRibbon(false);}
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
            string sites=string.Join("     ",Battle.Order.flags.Select((f,i)=>f.name+" · "+Owner(i)));
            ui.Text(c,Progress()+"     "+sites,32,90,862,54,22,White);
            string log=Battle.History.Count==0?"部队已部署，尚无交战或易手记录。":string.Join("\n",Battle.History.Reverse().Take(8));
            ui.Text(c,log,32,159,865,330,21,Sub,TextAnchor.UpperLeft);
            ui.Button(c,"CloseLog","返回战场",532,509,362,58,Dismiss,true);
        }
        private void Summary()
        {
            Frame(Page.Summary);Header("战团档案  /  战斗结算",false);var r=ui.Root;bool won=Battle.State==BattleState.Won;
            var card=ui.Pic(r,"PaperPanel",92,126,1256,540).rectTransform;
            ui.Pic(card,"Order"+(Battle.Stage+1),33,37,314,411,true);
            ui.Text(card,Battle.Order.title+"   /   第 "+Battle.Round+" 回合",392,48,795,52,24,Sub);
            ui.Text(card,won?(Battle.Replay?"重演完成":Corps.completed==Orders.Length?"远征完成":Corps.completed==3?"第一章完成":"作战胜利"):"行动受挫",388,103,789,85,57,won?Gold:Red);
            if(won)
            {
                string[] goals={"完成任务",Battle.Order.BonusGoal,"全员归队"};
                bool[] earned={true,Battle.Bonus,Battle.AllReturned};
                for(int i=0;i<3;i++)
                {
                    int x=393+i*250;ui.Pic(card,earned[i]?"Star":"StarOff",x,217,48,45,true);
                    ui.Text(card,goals[i],x+52,214,192,53,20,earned[i]?Gold:Sub);
                }
                string pay=Battle.Replay?"重演 · 保留战团编制":"首胜军费  +"+Battle.Order.pay;
                ui.Text(card,pay+"    /    历史最佳 "+Corps.Record(Battle.Stage).stars+" 星",393,289,780,76,26,White);
            }
            else
            {
                ui.Text(card,"行动受挫，战团已恢复至出发前的编制。",393,217,780,60,25,White);
                ui.Text(card,Battle.Report,393,292,770,70,22,Sub);
            }
            ui.Button(card,"ReturnHQ","返回战团司令部",393,405,466,67,LeaveBattle,true);
            if(!won)ui.Button(card,"Retry","再次出击",881,405,302,67,StartBattle);
            if(won)
            {
                var troops=Battle.Units.Where(u=>!u.enemy&&!u.IsConvoy).ToArray();
                string detail=string.Join("     ",troops.Select(u=>{
                    var p=Corps.roster.First(v=>v.id==u.id);
                    return p.CallSign+" "+p.hp+"/"+p.MaxHp+(Battle.Replay?"":p.Rank>u.rank?"  晋升 "+p.Rank:"  战功 +"+(u.hp>0?2:1));}));
                ui.Text(r,detail,92,683,952,61,21,Sub);
                ui.Button(r,"ResultRoster","前往整备",1065,686,286,59,()=>{ReleaseField();inspected=Mathf.Min(Corps.completed,Orders.Length-1);notice="战后编制已登记。可点击连队图像查看技能。";Roster();});
            }
            else ui.Text(r,"战团军费  "+Corps.credits+"       /       在册部队  "+Corps.roster.Count+" 连",92,691,1200,61,23,Sub);
        }
    }
}
