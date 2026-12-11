using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public static class ConquestSave
    {
        private static string Key=>Application.isEditor?"Frontier.Conquest.v1."+Hash128.Compute(Application.dataPath):"Frontier.Conquest.v1";

        public static void Write(Engagement battle)
        {
            PlayerPrefs.SetString(Key,JsonUtility.ToJson(ConquestCheckpoint.Capture(battle)));PlayerPrefs.Save();
        }
        public static bool ContinueFromTitle
        {
            get=>PlayerPrefs.GetInt(Key+".continue")==1;
            set{if(value)PlayerPrefs.SetInt(Key+".continue",1);else PlayerPrefs.DeleteKey(Key+".continue");PlayerPrefs.Save();}
        }
        public static void Clear(){PlayerPrefs.DeleteKey(Key);ContinueFromTitle=false;}
        public static ConquestCheckpoint Load()=>Read(PlayerPrefs.GetString(Key,""));

        [Serializable] private class Version {public int version;}
        [Serializable] private class FormerTroop {public int id,side,hp,vehicleId,kind;public Vector2Int pos;public bool moved,spent,fresh;}
        [Serializable] private class FormerVehicle {public int id,facility,driverId,hp,kind;public Vector2Int pos;public bool airborne;}
        [Serializable] private class FormerForces {public FormerTroop[] troops;public FormerVehicle[] vehicles;}

        public static ConquestCheckpoint Read(string json)
        {
            if(string.IsNullOrEmpty(json))return null;
            try
            {
                int version=JsonUtility.FromJson<Version>(json)?.version??0;
                if(version!=1 && version!=2)return null;
                var s=JsonUtility.FromJson<ConquestCheckpoint>(json);
                if(version==1 && !ConvertForces(s,JsonUtility.FromJson<FormerForces>(json)))return null;
                return Valid(s)?s:null;
            }
            catch(ArgumentException){return null;}
        }

        private static bool ConvertForces(ConquestCheckpoint s,FormerForces old)
        {
            if(old?.troops==null || old.vehicles==null || s.owners==null)return false;
            var units=new List<Counter>();
            foreach(var t in old.troops)
            {
                if(t==null || (t.kind!=0 && t.kind!=1) || t.side<0 || t.side>1)return false;
                int kind=t.kind==0?Engagement.LineInfantry:Engagement.ScoutInfantry;
                units.Add(new Counter {id=t.id,kind=kind,enemy=t.side==1,hp=t.hp,max=CombatRules.Unit(kind).hp,
                    cell=t.pos,moved=t.moved,fired=t.spent,fresh=t.fresh,facing=t.side==1?-1:1,mountId=t.vehicleId==0?-1:t.vehicleId});
            }
            var map=ConquestMap.Instance;
            if(s.owners.Length!=map.zones.Length)return false;
            foreach(var v in old.vehicles)
            {
                if(v==null||v.facility<0||v.facility>=map.facilities.Length)return false;
                var f=map.facilities[v.facility];
                if((int)f.kind!=v.kind)return false;
                int kind=f.kind==VehicleKind.Tank?Engagement.Tank:Engagement.Fighter;
                var driver=v.driverId==0?null:units.Find(u=>u.id==v.driverId);
                bool enemy=driver!=null?driver.enemy:(f.zone<0?f.side:s.owners[f.zone])==1;
                units.Add(new Counter {id=v.id,facility=v.facility,driverId=v.driverId==0?-1:v.driverId,
                    hp=v.hp,max=CombatRules.Unit(kind).hp,cell=v.pos,airborne=v.airborne,kind=kind,enemy=enemy,
                    moved=driver?.moved??false,fired=driver?.fired??false,fresh=driver?.fresh??false,facing=enemy?-1:1});
            }
            s.version=2;s.counters=units.ToArray();s.history=(s.history??Array.Empty<string>()).Reverse().Take(12).Reverse().ToArray();
            s.enemyOrder=Array.Empty<int>();s.nextEnemy=0;s.resumeFormerEnemy=s.turn==1 && s.winner<0;
            return true;
        }

        private static bool Valid(ConquestCheckpoint s)
        {
            var map=ConquestMap.Instance;
            if(s==null||s.mapId!=map.id||s.round<1||s.turn<0||s.turn>1||s.winner< -1||s.winner>1||
                s.tickets?.Length!=2||s.lastStand?.Length!=2||s.owners?.Length!=map.zones.Length||
                s.spawnReady?.Length!=map.zones.Length||s.facilityTimers?.Length!=map.facilities.Length||
                s.enemyOrder==null||s.nextEnemy<0||s.nextEnemy>s.enemyOrder.Length||s.counters==null||s.history==null||
                s.owners.Any(v=>v< -1||v>1)||s.facilityTimers.Any(v=>v< -1||v>map.refillRounds))return false;

            var byId=new Dictionary<int,Counter>();
            var seats=new HashSet<int>();var ground=new HashSet<Vector2Int>();var air=new HashSet<Vector2Int>();
            foreach(var u in s.counters)
            {
                if(u==null||u.id<0||u.id>=s.nextId||byId.ContainsKey(u.id)||!CombatRules.HasUnit(u.kind)||
                    u.max<=0||u.hp<0||u.hp>u.max||!map.Inside(u.cell)||u.facility< -1||u.facility>=map.facilities.Length)return false;
                byId.Add(u.id,u);
                if(u.OnField && !(u.airborne?air:ground).Add(u.cell))return false;
                if(u.OnField && !u.airborne && map.Terrain(u.cell)==Land.Water)return false;
                if(u.facility>=0)
                {
                    var f=map.facilities[u.facility];
                    if(u.kind!=(f.kind==VehicleKind.Tank?Engagement.Tank:Engagement.Fighter))return false;
                    if(u.hp>0 && (!seats.Add(u.facility)||s.facilityTimers[u.facility]!=-1))return false;
                }
                if(u.airborne && (!u.Type.aircraft||u.EmptyVehicle||!u.OnField))return false;
            }
            foreach(var u in s.counters)
            {
                if(u.driverId>=0 && (u.facility<0||u.hp==0||!byId.TryGetValue(u.driverId,out var d)||
                    !d.Type.infantry||d.hp==0||d.mountId!=u.id||d.cell!=u.cell||d.enemy!=u.enemy))return false;
                if(u.mountId>=0 && (!byId.TryGetValue(u.mountId,out var v)||v.driverId!=u.id))return false;
            }
            if(s.enemyOrder.Any(id=>!byId.ContainsKey(id))||s.enemyOrder.Distinct().Count()!=s.enemyOrder.Length||
                seats.Count!=s.facilityTimers.Count(v=>v==-1))return false;
            for(int side=0;side<2;side++)
                if(s.tickets[side]<0||s.tickets[side]>map.tickets||(s.lastStand[side] && s.tickets[side]!=0)||
                    (s.winner<0 && s.tickets[side]==0 && !s.lastStand[side])||
                    s.counters.Count(u=>u.hp>0 && u.facility<0 && u.enemy==(side==1))>map.unitLimit)return false;
            return true;
        }
    }
}
