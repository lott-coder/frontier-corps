using System;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public sealed partial class Engagement
    {
        public bool Contested(int site)
        {
            var counts=DistrictStrength(site);return counts.friendly>0 && counts.enemy>0;
        }
        public int ArmySize(int side)=>Units.Count(u=>u.hp>0 && u.facility<0 && u.enemy==(side==1));
        public bool CanSpawnZone(int site)
        {
            if(!Fighting || SiteOwner(site)!=ActingSide || !Conquest.spawnReady[site])return false;
            var counts=DistrictStrength(site);
            return (ActingSide==0?counts.enemy:counts.friendly)==0;
        }

        private void SetConquestOwner(int site,bool friendly)
        {
            Conquest.owners[site]=friendly?0:1;Conquest.spawnReady[site]=false;
            foreach(var v in Units.Where(v=>v.OnField && v.EmptyVehicle && ConquestLayout.facilities[v.facility].zone==site))
                v.enemy=!friendly;
        }
        private void OpenConquestSide(bool enemy)
        {
            Conquest.deployed=false;
            for(int i=0;i<Flags.Length;i++)Conquest.spawnReady[i]=SiteOwner(i)==(enemy?1:0);
        }

        public string DeploymentBlock(Vector2Int at)
        {
            if(!Fighting || Conquest==null)return "行动已结束";
            if(Conquest.tickets[ActingSide]==0)return "决战 · 兵力票已用尽";
            if(ArmySize(ActingSide)>=ConquestLayout.unitLimit)return "已达在场部队上限";
            if(Conquest.deployed)return "本回合已部署";
            if(ConquestLayout.HomeAt(at)!=ActingSide)
            {
                int site=DistrictAt(at);
                if(site<0||!ConquestLayout.SpawnCell(site,at))return "请选择营地或安全据点的出生格";
                if(SiteOwner(site)!=ActingSide)return "需要占领据点";
                if(Contested(site))return "争夺中，暂停出生";
                if(!CanSpawnZone(site))return "下个己方回合可用";
            }
            return Field.TryGetValue(at,out var land)&&land!=Land.Water&&At(at)==null?"":"出生格被占用";
        }

        public Vector2Int? FirstHomeSpawn()
        {
            foreach(var cell in ConquestLayout.homes[ActingSide])
                if(DeploymentBlock(cell)=="")return cell;
            return null;
        }

        public Counter DeployInfantry(int kind,Vector2Int at)
        {
            if((kind!=LineInfantry&&kind!=ScoutInfantry)||DeploymentBlock(at)!="")return null;
            int side=ActingSide;
            var unit=AddMapUnit(kind,side,at);unit.fresh=true;
            Conquest.deployed=true;Conquest.tickets[side]--;
            Conquest.lastStand[side]=Conquest.tickets[side]==0;
            MapReport((side==0?"我方":"敌方")+"增援"+unit.Name+"，余 "+Conquest.tickets[side]+" 票。");
            if(Conquest.lastStand[side])MapReport("进入决战，全灭或轮末少旗即败。");
            FinishAction(unit);return unit;
        }

        private void CheckConquestElimination()
        {
            for(int side=0;side<2;side++)
                if(Conquest.lastStand[side] && ArmySize(side)==0)
                { EndConquest(side,"决战中全军退出战场");return; }
        }
        private void EndConquest(int loser,string reason)
        {
            State=loser==0?BattleState.Lost:BattleState.Won;
            MapReport((loser==0?"我方":"敌方")+reason+"。");
        }
        private bool SettleConquestRound()
        {
            int diff=Conquest.owners.Count(v=>v==0)-Conquest.owners.Count(v=>v==1);
            if(diff==0)MapReport("轮末双方持旗数相同，兵力票保持。");
            else
            {
                int loser=diff>0?1:0;
                Conquest.tickets[loser]=Math.Max(0,Conquest.tickets[loser]-Math.Abs(diff));
                MapReport("轮末"+(loser==0?"我方":"敌方")+"少 "+Math.Abs(diff)+" 面旗，余 "+Conquest.tickets[loser]+" 票。");
                if(Conquest.tickets[loser]==0){EndConquest(loser,"因据点劣势耗尽兵力票");return false;}
            }
            for(int i=0;i<Conquest.facilityTimers.Length;i++)
            {
                if(Conquest.facilityTimers[i]<0)continue;
                if(Conquest.facilityTimers[i]>0)Conquest.facilityTimers[i]--;
                var f=ConquestLayout.facilities[i];
                if(Conquest.facilityTimers[i]>0 || At(f.pad)!=null || (f.zone>=0 && (SiteOwner(f.zone)<0 || Contested(f.zone))))continue;
                CreateMapVehicle(i);MapReport(f.name+"补充一台空载具。");
            }
            return true;
        }
    }
}
