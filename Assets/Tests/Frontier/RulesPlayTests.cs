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
            foes=new[]{new EnemyDeployment{x=3,y=1,kind=enemyKind},new EnemyDeployment{x=4,y=2,kind=0}},
            flags=new[]{new ObjectiveSite{x=2,y=2,name="西侧",approaches=new[]{new Place{x=2,y=3},new Place{x=1,y=3}}},
                new ObjectiveSite{x=5,y=2,name="东侧",approaches=new[]{new Place{x=5,y=3},new Place{x=6,y=2}}}}};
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

    private static Engagement MissionOnPlain(int stage)
    {
        var op=Orders.All[stage];var corps=CorpsCampaign.New();corps.Recruit();
        var field=new Dictionary<Vector2Int,Land>();
        for(int x=0;x<op.width;x++)for(int y=0;y<op.height;y++)field[new Vector2Int(x,y)]=Land.Plain;
        return new Engagement(op,stage,corps,field);
    }
    private static Engagement GreybridgeWithArtillery()
    {
        var b=MissionOnPlain(0);
        b.Units[0].cell=new Vector2Int(5,4);
        b.Units.First(u=>!u.enemy&&u.kind==2).cell=new Vector2Int(5,3);
        return b;
    }
    [TestCase(false)]
    [TestCase(true)]
    public void GreybridgeFieldArtilleryCanTipTheCountWithoutEntering(bool useSkill)
    {
        var b=GreybridgeWithArtillery();var scout=b.Units[0];var gun=b.Units.First(u=>!u.enemy&&u.kind==2);
        var guard=b.Units.Single(u=>u.enemy&&u.assignedSite==0);guard.hp=2;
        Assert.IsTrue(b.Move(scout,new Vector2Int(6,4)));Assert.IsFalse(b.Flags[0]);
        Assert.IsFalse(b.TakeBeats().Any(e=>e.kind==BeatKind.Capture));
        Assert.IsTrue(useSkill?b.Cast(gun,guard):b.Fire(gun,guard));
        Assert.AreEqual(-1,b.DistrictAt(gun.cell));Assert.AreEqual((1,0),b.DistrictStrength());
        Assert.AreEqual(BattleState.Won,b.State);
        var beats=b.TakeBeats();Assert.AreEqual(BeatKind.Capture,beats.Last().kind);
        Assert.AreEqual(1,beats.Count(e=>e.kind==BeatKind.Capture));
    }

    [Test] public void GreybridgePatrolAndEmptyTownDoNotClaimTheFlag()
    {
        var b=GreybridgeWithArtillery();
        var gun=b.Units.First(u=>!u.enemy&&u.kind==2);
        var patrol=b.Units.Single(u=>u.enemy&&u.assignedSite<0);
        var guard=b.Units.Single(u=>u.enemy&&u.assignedSite==0);
        patrol.hp=guard.hp=1;
        Assert.IsTrue(b.Fire(gun,patrol));Assert.AreEqual((0,1),b.DistrictStrength());
        b.EndPlayer();b.EndEnemy();
        Assert.IsTrue(b.Fire(gun,guard));Assert.AreEqual((0,0),b.DistrictStrength());
        Assert.AreEqual(BattleState.Player,b.State);Assert.IsFalse(b.Flags[0]);
        Assert.IsFalse(b.TakeBeats().Any(e=>e.kind==BeatKind.Capture));
        Assert.IsTrue(b.Move(b.Units[0],new Vector2Int(6,4)));Assert.AreEqual(BattleState.Won,b.State);
    }

    [Test] public void RetakeChangesOwnershipAndWritesOneHistoryEntry()
    {
        var b=Skirmish();var scout=b.Units[0];var point=b.Order.flags[0].Cell;
        Assert.IsTrue(b.Move(scout,point));Assert.IsTrue(b.Flags[0]);Assert.IsFalse(b.Move(scout,point));
        var events=b.TakeBeats();Assert.AreEqual(1,events.Count(e=>e.kind==BeatKind.Capture));
        b.EndPlayer();b.EndEnemy();Assert.IsTrue(b.Move(scout,new Vector2Int(3,3)));b.EndPlayer();
        var enemy=b.Units.First(e=>e.enemy);Assert.IsTrue(b.Move(enemy,point));Assert.IsFalse(b.Flags[0]);
        Assert.AreEqual(2,b.History.Count);Assert.AreEqual(1,b.TakeBeats().Count(e=>e.kind==BeatKind.Capture));
        Assert.IsFalse(b.Cast(enemy,b.Units[1]));
    }

    [Test] public void PassFallsOnlyWhenAttackersOutnumberDefenders()
    {
        var b=MissionOnPlain(1);var attackers=b.Units.Where(u=>u.enemy&&u.assignedSite==0).ToArray();
        attackers[0].cell=new Vector2Int(6,3);attackers[1].cell=new Vector2Int(6,4);
        Assert.IsTrue(b.EndPlayer());Assert.IsTrue(b.Move(attackers[0],new Vector2Int(5,3)));
        Assert.AreEqual((1,1),b.DistrictStrength());Assert.IsTrue(b.Flags[0]);Assert.AreEqual(BattleState.Enemy,b.State);
        Assert.IsTrue(b.Move(attackers[1],new Vector2Int(5,4)));
        Assert.AreEqual((1,2),b.DistrictStrength());Assert.IsFalse(b.Flags[0]);Assert.AreEqual(BattleState.Lost,b.State);
    }

    [Test] public void UndefendedPassCanFallToEnemyAIFromItsRealDeployment()
    {
        var b=MissionOnPlain(1);
        foreach(var ally in b.Units.Where(u=>!u.enemy))ally.cell=new Vector2Int(0,ally.id);
        for(int i=0;i<b.Order.limit && b.State==BattleState.Player;i++)
        {
            b.EndPlayer();
            while(b.State==BattleState.Enemy)b.StepEnemy();
        }
        Assert.AreEqual(BattleState.Lost,b.State);Assert.IsFalse(b.Flags[0]);
        var patrol=b.Units.Single(u=>u.enemy&&u.assignedSite<0);
        Assert.AreEqual(-1,b.DistrictAt(patrol.cell));
    }

    [TestCase(2)]
    [TestCase(5)]
    public void DoubleObjectivesRetainSeparateTiesAndOnlyWinTogether(int stage)
    {
        var b=MissionOnPlain(stage);
        var west=b.Order.flags[0];var east=b.Order.flags[1];
        b.Units[0].cell=west.approaches[0].Cell;
        b.Units[1].cell=east.approaches[0].Cell;
        var journal=BattleJournal.Capture(b);journal.flags[0]=true;
        var resumed=MissionOnPlain(stage);Assert.IsTrue(resumed.Restore(journal));
        CollectionAssert.AreEqual(new[]{true,false},resumed.Flags);
        Assert.AreEqual((1,1),resumed.DistrictStrength(0));Assert.AreEqual((1,1),resumed.DistrictStrength(1));
        var scout=resumed.Units[0];
        var exit=resumed.Reach(scout).Keys.First(cell=>resumed.DistrictAt(cell)<0);
        Assert.IsTrue(resumed.Move(scout,exit));Assert.IsFalse(resumed.Flags[0]);Assert.AreEqual(BattleState.Player,resumed.State);
        // Reopen the tied position and add a second unit on the east side.
        var extra=b.Units[2];
        extra.cell=east.approaches[1].Cell+Vector2Int.right;
        var assembled=MissionOnPlain(stage);journal=BattleJournal.Capture(b);journal.flags[0]=true;
        Assert.IsTrue(assembled.Restore(journal));
        Assert.IsTrue(assembled.Move(assembled.Units[2],east.approaches[1].Cell));
        CollectionAssert.AreEqual(new[]{true,true},assembled.Flags);Assert.AreEqual(BattleState.Won,assembled.State);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EscortNeedsBothTheDepotAndTheTruckAtTheFlag(bool truckFirst)
    {
        var b=MissionOnPlain(4);var depot=b.Order.flags[0];
        var truck=b.Units.Single(u=>u.IsConvoy);var scout=b.Units[0];
        truck.cell=new Vector2Int(10,4);scout.cell=new Vector2Int(7,4);
        if(truckFirst)
        {
            Assert.IsTrue(b.Move(truck,depot.Cell));Assert.AreEqual((1,1),b.DistrictStrength());
            Assert.IsFalse(b.Flags[0]);Assert.AreEqual(BattleState.Player,b.State);
            Assert.IsTrue(b.Move(scout,new Vector2Int(8,4)));Assert.AreEqual(BattleState.Won,b.State);
        }
        else
        {
            var guard=b.Units.Single(u=>u.enemy&&u.assignedSite==0);guard.hp=0;
            Assert.IsTrue(b.Move(scout,new Vector2Int(8,4)));Assert.IsTrue(b.Flags[0]);Assert.AreEqual(BattleState.Player,b.State);
            var restored=MissionOnPlain(4);Assert.IsTrue(restored.Restore(BattleJournal.Capture(b)));
            Assert.IsTrue(restored.Flags[0]);Assert.AreEqual(BattleState.Player,restored.State);
            Assert.IsTrue(restored.Move(restored.Units.Single(u=>u.IsConvoy),depot.Cell));
            Assert.AreEqual(BattleState.Won,restored.State);
        }
    }
}
