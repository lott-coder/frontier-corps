using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public sealed partial class Engagement
    {
        private readonly List<FieldBeat> beats=new List<FieldBeat>();
        private readonly List<string> history=new List<string>();
        public IReadOnlyList<string> History=>history;
        public FieldBeat[] TakeBeats(){var result=beats.ToArray();beats.Clear();return result;}

        private void Log(string text)
        {
            if(history.Count==12)history.RemoveAt(0);
            history.Add("R"+Round.ToString("00")+"  "+text);
        }
        public static int Heading(Vector2Int from,Vector2Int to)
        {
            float dx=(to.x-from.x)+.5f*((to.y&1)-(from.y&1));int dy=to.y-from.y;
            if(dy==0)return dx>=0?3:-3;
            if(dy>0)return dx>0?-2:2;
            return dx>=0?1:-1;
        }
        private void BeginSide(bool enemy)
        {
            foreach(var u in Units)
            {
                if(u.enemy==enemy){u.moved=false;u.fired=false;u.fresh=false;u.shield=0;}
                else {u.mark=0;if(u.slowUntil<=Round)u.slow=0;}
            }
            if(Conquest!=null)OpenConquestSide(enemy);
        }
        public bool SkillReady(Counter actor)=>Active(actor)&&actor.Skill!=null&&!actor.fired&&!actor.fresh&&actor.readyRound<=Round&&(!actor.Type.aircraft||actor.airborne);
        public bool CanCast(Counter a,Counter t)
        {
            if(!SkillReady(a)||t==null||!t.OnField||!Units.Contains(t))return false;
            var s=a.Skill;
            if(s.aim=="self"&&a!=t || s.aim=="enemy"&&a.enemy==t.enemy || s.aim=="ally"&&a.enemy!=t.enemy)return false;
            if(s.aim=="enemy"&&!CanEngageLayer(a,t))return false;
            return Distance(a.cell,t.cell)<=s.range && s.effects.Any(e=>SkillEffects.Applicable(e,a,t));
        }
        public bool Cast(Counter a,Counter t)
        {
            if(!CanCast(a,t))return false;
            var s=a.Skill;int hp=t.hp;
            var beat=new FieldBeat{kind=BeatKind.Skill,actor=a,target=t,from=a.cell,to=t.cell,caption=s.name,fx=s.fx};
            beats.Add(beat);
            foreach(var e in s.effects)
                if(t.hp>0&&SkillEffects.Applicable(e,a,t))SkillEffects.Apply(e,this,a,t);
            beat.remaining=t.hp;beat.lostHp=Math.Min(0,hp-t.hp);
            a.fired=a.moved=true;a.readyRound=Round+s.cooldown;
            Report=(a.enemy?"敌方":"我方")+a.Name+" 施放「"+s.name+"」 · "+t.Name;Log(Report);
            FinishAction(a);return true;
        }
        private bool TryEnemySkill(Counter a)
        {
            if(!SkillReady(a))return false;
            var s=a.Skill;
            var targets=Units.Where(t=>CanCast(a,t))
                .OrderBy(t=>s.aim=="ally"?t.hp/(float)t.max:t.hp).ThenBy(t=>t.id);
            foreach(var t in targets)
            {
                if(s.aim=="self" && (a.hp==a.max || Units.Any(enemy=>CanFire(a,enemy))))continue;
                if(s.effects.Any(e=>e.op=="mark")&&!Units.Any(other=>other!=a&&other.enemy==a.enemy&&other.hp>0&&!other.fired&&Distance(other.cell,t.cell)<=other.Type.range+1))continue;
                return Cast(a,t);
            }
            return false;
        }
    }
}
