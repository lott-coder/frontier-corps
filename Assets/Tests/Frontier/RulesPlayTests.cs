using System.Collections.Generic;
using System.Linq;
using Frontier;
using NUnit.Framework;
using UnityEngine;

public sealed class RulesPlayTests
{
    private static Engagement Skirmish(int enemyKind=1)
    {
        var c=CorpsCampaign.New();c.credits=300;c.Recruit();c.Recruit();
        c.roster[1].deployed=false;c.roster[3].deployed=true;
        var op=new Operation {title="rules",map="rules",mode="double",limit=9,
            spawns=new[]{new Place{x=0,y=1},new Place{x=2,y=1},new Place{x=1,y=1}},
            foes=new[]{new Place{x=3,y=1,kind=enemyKind},new Place{x=4,y=2,kind=0}},
            flags=new[]{new Place{x=2,y=2,name="西侧"},new Place{x=5,y=2,name="东侧"}}};
        var tiles=new Dictionary<Vector2Int,Land>();
        for(int x=0;x<7;x++)for(int y=0;y<5;y++)tiles[new Vector2Int(x,y)]=Land.Plain;
        tiles[new Vector2Int(0,2)]=Land.Rough;tiles[new Vector2Int(1,2)]=Land.Water;
        return new Engagement(op,0,c,tiles);
    }

    [Test] public void RoleCostsRouteAndShotUseTheSameRulesAsPreview()
    {
        var b=Skirmish();var scout=b.Units.First(u=>u.kind==0&&!u.enemy);
        var gun=b.Units.First(u=>u.kind==2);var enemy=b.Units.First(u=>u.enemy);
        Assert.AreEqual(1,b.Reach(scout)[new Vector2Int(0,2)]);
        Assert.IsFalse(b.Reach(scout).ContainsKey(new Vector2Int(1,2)));
        int hp=enemy.hp;int damage=b.Damage(gun,enemy);
        Assert.AreEqual(gun.Type.power+2,damage);Assert.AreEqual(hp,enemy.hp);
        Assert.IsTrue(b.Fire(gun,enemy));Assert.AreEqual(hp-damage,enemy.hp);
        var start=scout.cell;Assert.IsTrue(b.Move(scout,new Vector2Int(0,3)));
        var route=b.TakeBeats().Last(m=>m.kind==BeatKind.Move).route;
        Assert.AreEqual(start,route.First());Assert.AreEqual(scout.cell,route.Last());
        for(int i=1;i<route.Count;i++){Assert.AreEqual(1,Engagement.Distance(route[i-1],route[i]));Assert.AreNotEqual(Land.Water,b.Field[route[i]]);}
    }

    [Test] public void MarkSuppressionCooldownAndHealthSurviveRestore()
    {
        var b=Skirmish();var scout=b.Units[0];var gun=b.Units.First(u=>u.kind==2);var target=b.Units.First(u=>u.enemy);
        Assert.IsFalse(b.Cast(scout,gun));Assert.AreEqual(0,scout.readyRound);
        Assert.IsTrue(b.CanCast(scout,target));Assert.AreEqual(0,target.mark);
        Assert.IsTrue(b.Cast(scout,target));Assert.AreEqual(2,target.mark);Assert.IsFalse(b.Cast(scout,target));
        Assert.IsTrue(b.Cast(gun,target));Assert.AreEqual(2,target.slow);Assert.AreEqual(1,target.Mobility);
        var snapshot=BattleJournal.Capture(b);var restored=Skirmish();Assert.IsTrue(restored.Restore(snapshot));
        Assert.AreEqual(2,restored.Units.First(u=>u.enemy).mark);Assert.AreEqual(3,restored.Units[0].readyRound);
        b.EndPlayer();b.EndEnemy();Assert.AreEqual(0,target.mark);Assert.AreEqual(0,target.slow);
        Assert.IsFalse(b.SkillReady(scout));b.EndPlayer();b.EndEnemy();Assert.IsTrue(b.SkillReady(scout));
    }

    [Test] public void EngineerRepairsConvoyAndDoesNotOverheal()
    {
        var b=Skirmish();var engineer=b.Units.First(u=>u.kind==4);
        var truck=new Counter{id=90,kind=3,cell=new Vector2Int(1,0),hp=8,max=10};b.Units.Add(truck);
        Assert.IsFalse(b.CanCast(engineer,b.Units[0]));Assert.IsTrue(b.Cast(engineer,truck));
        Assert.AreEqual(10,truck.hp);Assert.AreEqual(-2,b.TakeBeats().Single().lostHp);Assert.IsFalse(b.CanFire(truck,b.Units.Last(u=>u.enemy)));
    }

    [Test] public void EnemySkillRestoresAtTheNextActor()
    {
        var b=Skirmish(2);b.EndPlayer();b.StepEnemy();
        var caster=b.Units.First(u=>u.enemy);Assert.IsTrue(caster.fired);Assert.AreEqual(4,caster.readyRound);
        Assert.IsTrue(b.Units.Any(u=>!u.enemy && u.slow==2));
        Assert.IsTrue(b.TakeBeats().Any(e=>e.kind==BeatKind.Skill&&e.caption=="压制射击"));
        var restored=Skirmish(2);Assert.IsTrue(restored.Restore(BattleJournal.Capture(b)));
        Assert.AreEqual(1,restored.NextEnemy);restored.StepEnemy();
        Assert.IsFalse(restored.TakeBeats().Any(e=>e.actor.id==caster.id));
    }

    [Test] public void RetakeChangesOwnershipAndWritesOneHistoryEntry()
    {
        var b=Skirmish();var scout=b.Units[0];var point=b.Order.flags[0].Cell;
        Assert.IsTrue(b.Move(scout,point));Assert.IsTrue(b.Flags[0]);Assert.IsFalse(b.Move(scout,point));
        var events=b.TakeBeats();Assert.AreEqual(1,events.Count(e=>e.kind==BeatKind.Capture));
        b.EndPlayer();b.EndEnemy();Assert.IsTrue(b.Move(scout,new Vector2Int(2,3)));b.EndPlayer();
        var enemy=b.Units.First(e=>e.enemy);Assert.IsTrue(b.Move(enemy,point));Assert.IsFalse(b.Flags[0]);
        Assert.AreEqual(2,b.History.Count);Assert.AreEqual(1,b.TakeBeats().Count(e=>e.kind==BeatKind.Capture));
        Assert.IsFalse(b.Cast(enemy,b.Units[1]));
    }
}
