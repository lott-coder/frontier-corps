using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    [Serializable] public class Place { public int x,y; public string name; public int kind; public Vector2Int Cell => new Vector2Int(x,y); }
    [Serializable] public sealed class EnemyDeployment : Place { public bool assault; }
    [Serializable] public sealed class ObjectiveSite : Place
    {
        public Place[] approaches;
        public IEnumerable<Vector2Int> Cells => approaches.Select(p=>p.Cell).Prepend(Cell);
    }
    [Serializable] public class Operation
    {
        public string title,region,brief,map,mode;
        public int x,y,width,height,limit,pay,par;
        public Place convoy;
        public Place[] spawns;
        public ObjectiveSite[] flags;
        public EnemyDeployment[] foes;
        [NonSerialized] public ConquestMap conquestLayout;
        public string Objective => mode=="conquest" ? "夺取据点，消耗敌方兵力票" : mode=="hold" ? "守住据点 "+limit+" 回合" : mode=="double" ? "同时控制两座据点" : mode=="escort" ? "控制仓站并将补给车送达旗格" : "夺取"+flags[0].name+" · 区内兵力占优";
        public string BonusGoal => mode=="hold" ? "击退至少两支敌军" : par+" 回合内完成";
    }
    [Serializable] public class Orders
    {
        public Operation[] missions;
        private static Operation[] cache;
        public static Operation[] All => cache ?? (cache=JsonUtility.FromJson<Orders>(Resources.Load<TextAsset>("Operations").text).missions);
    }
    [Serializable] public class Platoon
    {
        public int id,kind,hp,xp,kit; public bool deployed; public string equipped;
        public string SkillId => Rank>=1&&!string.IsNullOrEmpty(equipped)&&equipped==Type.alternate?equipped:Type.skill;
        public int Rank => Math.Min(3,xp/2);
        public UnitRule Type => CombatRules.Unit(kind);
        public int MaxHp => Type.hp+Rank+(kit==2?2:0);
        public string CallSign => "第 "+(id+1)+" 连";
        public Platoon(int id,int kind){this.id=id;this.kind=kind;hp=Type.hp;deployed=true;}
    }
    [Serializable] public class CorpsCampaign
    {
        public int version=1, credits=100, completed;
        public BattleJournal sortie;
        public List<ServiceRecord> records=new List<ServiceRecord>();
        public List<Platoon> roster=new List<Platoon>();
        public static CorpsCampaign New()
        {
            var c=new CorpsCampaign();
            c.roster.Add(new Platoon(0,0));c.roster.Add(new Platoon(1,1));
            return c;
        }
        public int InLine => roster.Count(p=>p.deployed);
        public int RepairPrice(Platoon p) => (p.MaxHp-p.hp)*4;
        public bool Repair(Platoon p)
        {
            int price=RepairPrice(p);
            if(price<=0 || price>credits || !roster.Contains(p)) return false;
            credits-=price;p.hp=p.MaxHp;return true;
        }
        public bool Toggle(Platoon p)
        {
            if(!roster.Contains(p) || (p.deployed ? InLine<=1 : InLine>=3))return false;
            p.deployed=!p.deployed;return true;
        }
        public bool Recruit()
        {
            var rules=CombatRules.All;int slot=roster.Count-2;
            if(slot<0 || slot>=rules.recruitment.Length || credits<rules.recruitPrice)return false;
            var p=new Platoon(roster.Max(r=>r.id)+1,rules.recruitment[slot]);
            p.deployed=InLine<3;
            roster.Add(p);credits-=rules.recruitPrice;return true;
        }
        public bool Equip(Platoon p,string id)
        {
            if(!roster.Contains(p)||sortie!=null||p.Rank<1||string.IsNullOrEmpty(id)||id==p.SkillId||
                (id!=p.Type.skill&&id!=p.Type.alternate))return false;
            p.equipped=id;return true;
        }
        public bool Refit(Platoon unit,int kit)
        {
            if(!roster.Contains(unit) || unit.Rank<1 || kit<1 || kit>2 || unit.kit==kit || credits<45)return false;
            int damage=unit.MaxHp-unit.hp;
            credits-=45;unit.kit=kit;unit.hp=Math.Max(1,unit.MaxHp-damage);return true;
        }
        public ServiceRecord Record(int stage)
        {
            if(records==null)records=new List<ServiceRecord>();
            while(records.Count<=stage)records.Add(new ServiceRecord());
            if(records[stage]==null)records[stage]=new ServiceRecord();
            return records[stage];
        }
        public bool Settle(Engagement battle)
        {
            if(battle==null || battle.Stage<0 || battle.State!=BattleState.Won || battle.Settled || battle.Stage>completed)return false;
            battle.Settled=true;
            var record=Record(battle.Stage);
            record.stars=Math.Max(record.stars,battle.Stars);
            record.bestRound=record.bestRound==0?battle.Round:Math.Min(record.bestRound,battle.Round);
            if(!battle.Replay)
            {
                foreach(var unit in battle.Units.Where(u=>!u.enemy&&!u.IsConvoy))
                {
                    var p=roster.Find(r=>r.id==unit.id);
                    p.xp+=unit.hp>0?2:1;
                    p.hp=Math.Min(p.MaxHp,Math.Max(1,unit.hp)+1);
                }
                completed++;credits+=battle.Order.pay;
            }
            sortie=null;return true;
        }
    }
    public static class CorpsSave
    {
        // The test clone and the main Editor have separate local campaigns.
        private static string Key => Application.isEditor ? "Frontier.Corps.v1."+Hash128.Compute(Application.dataPath) : "Frontier.Corps.v1";
        public static bool Exists => PlayerPrefs.HasKey(Key);
        public static void Write(CorpsCampaign c){PlayerPrefs.SetString(Key,JsonUtility.ToJson(c));PlayerPrefs.Save();}
        public static CorpsCampaign Load()
        {
            var json=PlayerPrefs.GetString(Key,"");
            if(json.Length>0)
            {
                try
                {
                    var c=JsonUtility.FromJson<CorpsCampaign>(json);
                    if(c!=null && c.version==1 && c.completed>=0 && c.completed<=Orders.All.Length && c.credits>=0 &&
                        c.roster!=null && c.roster.Count>=2 && c.roster.Count<=2+CombatRules.All.recruitment.Length &&
                        c.roster.All(p=>p!=null && CombatRules.HasUnit(p.kind) && !p.Type.delivery && p.kit>=0 && p.kit<=2 && p.hp>0 && p.xp>=0 && p.hp<=p.MaxHp) &&
                        c.InLine>=1 && c.InLine<=3 && c.roster.Select(p=>p.id).Distinct().Count()==c.roster.Count)
                    {
                        // Unity serializes an empty inline object for some null class fields in older saves.
                        var j=c.sortie;
                        if(j!=null && (string.IsNullOrEmpty(j.map)||j.counters==null||j.counters.Length==0||
                            j.stage<0||j.stage>c.completed||j.stage>=Orders.All.Length))c.sortie=null;
                        return c;
                    }
                }
                catch(ArgumentException){ }
            }
            return CorpsCampaign.New();
        }
    }
}
