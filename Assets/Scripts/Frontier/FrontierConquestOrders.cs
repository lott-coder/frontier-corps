using System;
using System.Linq;
using UnityEngine;
using static Frontier.CorpsDesk;

namespace Frontier
{
    public sealed partial class FrontierGame
    {
        private void SwitchMapLayer()
        {
            if(IsAnimating||modal!=null||mapPick!=MapPick.None)return;
            airLayer=!airLayer;
            if(!targeting && mapFocus.HasValue)
            {
                var local=Battle.At(mapFocus.Value,airLayer);
                if(local!=null && !local.enemy && !local.EmptyVehicle)selected=local;
                else if(selected!=null && !selected.airborne)selected=null;
            }
            fieldHint=airLayer?"空中层 · 点选战机或攻击目标。":"地面层 · 点选地面部队或攻击目标。";
            DrawField();
        }

        private void MapOrders()
        {
            if(IsAnimating||modal!=null||Battle.State!=BattleState.Player)return;
            var shade=ui.Fill(ui.Root,"Map commands",0,0,1440,810,new Color(0,0,0,.70f));
            shade.raycastTarget=true;modal=shade.rectTransform;
            var card=ui.Pic(modal,"PaperPanel",324,117,792,577).rectTransform;
            ui.Heading(card,"战场指令",32,19,530,61,36,Gold);
            string info=mapFocus.HasValue?DescribeMapCell(mapFocus.Value):ConquestProgress();
            ui.Text(card,info,33,87,724,74,21,White);
            var free=Battle.FirstHomeSpawn();
            bool canDeploy=free.HasValue;
            ui.Text(card,canDeploy?"增援消耗 1 票，本回合可部署一支。":Battle.DeploymentBlock(Battle.ConquestLayout.homes[0][0]),33,166,720,36,20,Sub);
            ui.Button(card,"ConquestLine","增援普通步兵",33,209,337,52,()=>StartMapPick(MapPick.Deploy,Engagement.LineInfantry),false,canDeploy);
            ui.Button(card,"ConquestScout","增援侦察步兵",388,209,370,52,()=>StartMapPick(MapPick.Deploy,Engagement.ScoutInfantry),false,canDeploy);
            int row=0;
            void Command(string id,string label,Action execute,bool available=true)
            {
                ui.Button(card,id,label,33+(row%3)*242,292+(row/3)*60,230,50,execute,false,available);row++;
            }
            var actor=selected;
            if(actor!=null)
            {
                foreach(var vehicle in Battle.Units.Where(v=>Battle.CanBoard(actor,v)))
                {
                    var choice=vehicle;
                    Command("ConquestBoardVehicle"+choice.id,"登乘"+choice.Name,()=>{
                        if(Battle.Board(actor,choice))FinishMapOrder(choice);
                    });
                }
                if(actor.driverId>=0)
                {
                    if(actor.Type.aircraft)
                        Command(actor.airborne?"ConquestLand":"ConquestTakeOff",actor.airborne?"降落":"起飞",()=>{
                            if(Battle.ToggleFlight(actor))FinishMapOrder(actor);
                        },Battle.CanFly(actor));
                    if(!actor.airborne)Command("ConquestExit",actor.Type.aircraft?"离机":"下车",()=>StartMapPick(MapPick.Exit,0),
                        ConquestMap.Neighbors(actor.cell).Any(p=>Battle.CanExit(actor,p)));
                }
            }
            if(row==0)ui.Text(card,"选中步兵后可在空坦克旁或本方登机格登乘。",33,293,725,59,20,Sub);
            ui.Button(card,"CloseMapOrders","返回战场",490,476,266,57,Dismiss,true);
        }

        private void StartMapPick(MapPick order,int kind)
        {
            Dismiss();mapPick=order;reinforceKind=kind;airLayer=false;targeting=false;
            if(order==MapPick.Deploy)selected=null;
            fieldHint=order==MapPick.Deploy?"点亮起的出生格部署步兵。":"选择相邻的空地，让原驾驶员离开载具。";
            DrawField();
        }
        private bool CanPickMapCell(Vector2Int p)=>mapPick==MapPick.Deploy?Battle.DeploymentBlock(p)=="":Battle.CanExit(selected,p);
        private void PickMapOrder(Vector2Int p)
        {
            var unit=mapPick==MapPick.Deploy?Battle.DeployInfantry(reinforceKind,p):Battle.ExitVehicle(selected,p);
            if(unit==null){fieldHint=mapPick==MapPick.Deploy?Battle.DeploymentBlock(p):"请选择相邻的高亮空地。";DrawField();return;}
            FinishMapOrder(unit);
        }
        private void FinishMapOrder(Counter unit)
        {
            Dismiss();selected=unit;mapFocus=unit.cell;airLayer=unit.airborne;mapPick=MapPick.None;targeting=false;
            fieldHint="";Sound("supply_get");StartCoroutine(PlayerOrder());
        }
        private void CancelMapOrder(){mapPick=MapPick.None;fieldHint="";DrawField();}
    }
}
