using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public enum VehicleKind { Tank, Fighter }

    // Map-specific state. All soldiers, vehicles and their actions live in Engagement.Units.
    [Serializable] public class ConquestState
    {
        public int nextId;
        public int[] owners,tickets,facilityTimers,enemyOrder;
        public bool[] spawnReady,lastStand;
        public bool deployed;

        internal static ConquestState New(ConquestMap map)
        {
            var state=new ConquestState {
                tickets=new[]{map.tickets,map.tickets},lastStand=new bool[2],
                owners=Enumerable.Repeat(-1,map.zones.Length).ToArray(),spawnReady=new bool[map.zones.Length],
                facilityTimers=Enumerable.Repeat(-1,map.facilities.Length).ToArray(),enemyOrder=Array.Empty<int>()
            };
            foreach(var f in map.facilities)if(f.zone>=0)state.owners[f.zone]=f.side;
            return state;
        }

        internal void CopyTo(ConquestState destination)
        {
            destination.nextId=nextId;destination.deployed=deployed;
            destination.tickets=(int[])tickets.Clone();destination.owners=(int[])owners.Clone();
            destination.facilityTimers=(int[])facilityTimers.Clone();destination.enemyOrder=(int[])enemyOrder.Clone();
            destination.lastStand=(bool[])lastStand.Clone();destination.spawnReady=(bool[])spawnReady.Clone();
        }
    }

    [Serializable] public sealed class ConquestCheckpoint : ConquestState
    {
        public int version=2,nextEnemy,round,turn,winner=-1;
        public string mapId;
        public Counter[] counters;
        public string[] history;
        [NonSerialized] internal bool resumeFormerEnemy;

        internal static ConquestCheckpoint Capture(Engagement battle)
        {
            var snapshot=new ConquestCheckpoint {
                mapId=battle.ConquestLayout.id,round=battle.Round,nextEnemy=battle.NextEnemy,turn=battle.State==BattleState.Enemy?1:0,
                winner=battle.State==BattleState.Won?0:battle.State==BattleState.Lost?1:-1,
                counters=battle.Units.ToArray(),history=battle.History.ToArray()
            };
            battle.Conquest.CopyTo(snapshot);return snapshot;
        }
    }

    public sealed partial class Engagement
    {
        public const int LineInfantry=5,ScoutInfantry=6,Fighter=7,Tank=1;
        public ConquestState Conquest { get; private set; }
        public ConquestMap ConquestLayout => Order.conquestLayout;
        public int SiteOwner(int site)=>Conquest==null?(Flags[site]?0:1):Conquest.owners[site];
        private int ActingSide=>State==BattleState.Enemy?1:0;
        private bool Fighting=>State==BattleState.Player||State==BattleState.Enemy;

        private void StartConquestMap()
        {
            Conquest.nextId=Units.Max(u=>u.id)+1;
            for(int i=0;i<Flags.Length;i++)Flags[i]=Conquest.owners[i]==0;
            for(int i=0;i<ConquestLayout.facilities.Length;i++)CreateMapVehicle(i);
            OpenConquestSide(false);
            Report="从安全据点增援，争夺三处旗区。轮末少旗一方损失兵力票。";Log(Report);
        }

        public void RestoreConquest(ConquestCheckpoint save)
        {
            save.CopyTo(Conquest);
            Units.Clear();Units.AddRange(save.counters.Select(u=>u.Copy()));
            history.Clear();history.AddRange(save.history);
            Round=save.round;NextEnemy=save.nextEnemy;
            State=save.winner==0?BattleState.Won:save.winner==1?BattleState.Lost:save.turn==1?BattleState.Enemy:BattleState.Player;
            for(int i=0;i<Flags.Length;i++)Flags[i]=save.owners[i]==0;
            Report=history.LastOrDefault()??"征服记录已恢复。";
            if(save.resumeFormerEnemy)PrepareConquestEnemy();
        }

        private Counter AddMapUnit(int kind,int side,Vector2Int cell,int facility=-1)
        {
            var unit=new Counter {id=Conquest.nextId++,kind=kind,enemy=side==1,hp=CombatRules.Unit(kind).hp,
                max=CombatRules.Unit(kind).hp,facing=side==1?-1:1,cell=cell,facility=facility};
            Units.Add(unit);return unit;
        }

        private void CreateMapVehicle(int facility)
        {
            var f=ConquestLayout.facilities[facility];
            AddMapUnit(f.kind==VehicleKind.Tank?Tank:Fighter,f.zone<0?f.side:SiteOwner(f.zone),f.pad,facility);
            Conquest.facilityTimers[facility]=-1;
        }

        private void MapReport(string text){Report=text;Log(text);}
    }
}
