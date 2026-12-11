using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frontier
{
    [Serializable] public sealed class UnitRule
    {
        public int id,hp,move,range,power;
        public TraitRule[] traits;
        public string name,role,trait,art,hostile,skill,alternate,moveClip;
        public bool delivery;
        public bool infantry,aircraft;
    }
    [Serializable] public sealed class EffectRule
    {
        public string op,label; public int amount,rankStep;
        public int Value(int rank)=>amount+(rankStep>0?rank/rankStep:0);
    }
    [Serializable] public sealed class SkillRule
    {
        public string id,name,aim,description,fx;
        public int range,cooldown;
        public EffectRule[] effects;
        public string Ratings(int rank)=>string.Join(" · ",Array.ConvertAll(effects,e=>e.label+e.Value(rank)));
    }
    [Serializable] public sealed class CombatRules
    {
        public UnitRule[] units;
        public SkillRule[] skills;
        public int[] recruitment;
        public int recruitPrice;
        private readonly Dictionary<int,UnitRule> byUnit=new Dictionary<int,UnitRule>();
        private readonly Dictionary<string,SkillRule> bySkill=new Dictionary<string,SkillRule>();
        private static CombatRules current;
        public static CombatRules All
        {
            get
            {
                if(current!=null)return current;
                var data=JsonUtility.FromJson<CombatRules>(Resources.Load<TextAsset>("CombatRules").text);
                // Runtime dictionaries are constructed independently of Unity's deserializer.
                var value=new CombatRules{units=data.units,skills=data.skills,recruitment=data.recruitment,recruitPrice=data.recruitPrice};
                foreach(var s in value.skills)
                {
                    if(s.effects==null||s.effects.Length==0||s.cooldown<1||
                       (s.aim!="self"&&s.aim!="enemy"&&s.aim!="ally"))throw new InvalidOperationException("技能配置无效 "+s.id);
                    foreach(var e in s.effects)if(!SkillEffects.Supports(e.op))throw new InvalidOperationException("未知效果 "+e.op);
                    value.bySkill.Add(s.id,s);
                }
                foreach(var u in value.units)
                {
                    if(!string.IsNullOrEmpty(u.alternate)&&!value.bySkill.ContainsKey(u.alternate))throw new InvalidOperationException("未知备选技能 "+u.alternate);
                    if(u.hp<1||u.move<1||(!string.IsNullOrEmpty(u.skill)&&!value.bySkill.ContainsKey(u.skill)))throw new InvalidOperationException("兵种配置无效 "+u.id);
                    if(u.traits==null)u.traits=Array.Empty<TraitRule>();
                    foreach(var t in u.traits)if(!UnitTraits.Supports(t.op))throw new InvalidOperationException("未知兵种特性 "+t.op);
                    value.byUnit.Add(u.id,u);
                }
                foreach(int id in value.recruitment)if(!value.byUnit.ContainsKey(id))throw new InvalidOperationException("未知招募兵种 "+id);
                current=value;return value;
            }
        }
        public static UnitRule Unit(int id)=>All.byUnit[id];
        public static bool HasUnit(int id)=>All.byUnit.ContainsKey(id);
        public static SkillRule Skill(string id)=>!string.IsNullOrEmpty(id)&&All.bySkill.TryGetValue(id,out var s)?s:null;
    }

    public enum BeatKind { Move,Attack,Capture,Skill }
    public sealed class FieldBeat
    {
        public BeatKind kind;
        public Counter actor,target;
        public Vector2Int from,to;
        public List<Vector2Int> route;
        public int site,lostHp,lostShield,remaining;
        public string caption,fx;
    }

    public static class SkillEffects
    {
        private sealed class Handler
        {
            public Func<Counter,int,bool> Applicable;
            public Action<Engagement,Counter,Counter,int> Apply;
            public Handler(Func<Counter,int,bool> can,Action<Engagement,Counter,Counter,int> apply){Applicable=can;Apply=apply;}
        }
        private static readonly Dictionary<string,Handler> Handlers=new Dictionary<string,Handler>{
            {"mark",new Handler((t,v)=>t.mark<v,(b,a,t,v)=>t.mark=Math.Max(t.mark,v))},
            {"shield",new Handler((t,v)=>t.shield<v,(b,a,t,v)=>t.shield=Math.Max(t.shield,v))},
            {"heal",new Handler((t,v)=>t.hp<t.max,(b,a,t,v)=>t.hp=Math.Min(t.max,t.hp+v))},
            {"slow",new Handler((t,v)=>t.slow<v,(b,a,t,v)=>{t.slow=Math.Max(t.slow,v);t.slowUntil=b.Round+(t.enemy?0:1);})},
            {"damage",new Handler((t,v)=>t.hp>0,(b,a,t,v)=>b.Hit(a,t,v))}
        };
        public static bool Supports(string op)=>Handlers.ContainsKey(op);
        public static bool Applicable(EffectRule e,Counter a,Counter t)=>Handlers[e.op].Applicable(t,e.Value(a.rank));
        public static void Apply(EffectRule e,Engagement b,Counter a,Counter t)=>Handlers[e.op].Apply(b,a,t,e.Value(a.rank));
    }
}
