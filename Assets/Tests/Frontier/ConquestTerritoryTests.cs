using System.Collections.Generic;
using System.Linq;
using Frontier;
using NUnit.Framework;
using UnityEngine;

internal static class RiverbendFixture
{
    internal static Engagement Start(CorpsCampaign corps=null)
    {
        var map=ConquestMap.Instance;
        var tiles=new Dictionary<Vector2Int,Land>();
        for(int y=0;y<map.height;y++)for(int x=0;x<map.width;x++)
        {var p=new Vector2Int(x,y);tiles[p]=map.Terrain(p);}
        return new Engagement(map.Operation(),-1,corps??CorpsCampaign.New(),tiles);
    }
    // Resolve the two phase boundaries, holding enemy field orders for deterministic rule fixtures.
    internal static void Round(Engagement b){Assert.IsTrue(b.EndPlayer());b.EndEnemy();}
    internal static Counter Ground(Engagement b,int side,int kind,Vector2Int p)
    {
        var t=new Counter {id=b.Conquest.nextId++,kind=kind,enemy=side==1,hp=CombatRules.Unit(kind).hp,max=CombatRules.Unit(kind).hp,cell=p};
        b.Units.Add(t);return t;
    }
}

public sealed class ConquestTerritoryTests
{
    [Test] public void RiverbendUsesCampaignRosterWithRankKitAndEquippedSkill()
    {
        var corps=CorpsCampaign.New();corps.credits=400;corps.Recruit();corps.Recruit();
        corps.roster[0].deployed=false;corps.roster[3].deployed=true;
        var p=corps.roster[1];p.xp=4;p.kit=2;p.hp=9;p.equipped=p.Type.alternate;
        var b=RiverbendFixture.Start(corps);
        var starters=b.Units.Where(u=>!u.enemy&&u.facility<0).ToArray();
        CollectionAssert.AreEqual(corps.roster.Where(v=>v.deployed).Select(v=>v.id),starters.Select(u=>u.id));
        Assert.AreEqual(3,starters.Length);
        foreach(var u in starters)
        {
            var source=corps.roster.Single(v=>v.id==u.id);
            Assert.AreSame(source.Type,u.Type);Assert.AreEqual(source.hp,u.hp);Assert.AreEqual(source.MaxHp,u.max);
            Assert.AreEqual(source.Rank,u.rank);Assert.AreEqual(source.kit,u.kit);Assert.AreEqual(source.SkillId,u.Skill.id);
        }
        Assert.AreEqual(216,b.Field.Count);
        CollectionAssert.AreEqual(new[]{18,18},b.Conquest.tickets);
        CollectionAssert.AreEqual(new[]{0,-1,1},b.Conquest.owners);
        Assert.AreEqual(4,b.Units.Count(u=>u.EmptyVehicle));
    }

    [Test] public void ScoutReinforcementCapturesBridgeAndMustWaitOneTurnToSpawn()
    {
        var b=RiverbendFixture.Start();var bridge=b.ConquestLayout.zones[1];
        var scout=b.DeployInfantry(Engagement.ScoutInfantry,b.ConquestLayout.zones[0].center);
        Assert.NotNull(scout);Assert.IsFalse(b.SkillReady(scout));Assert.IsTrue(b.Move(scout,bridge.center));
        Assert.AreEqual(0,b.SiteOwner(1));Assert.IsFalse(b.CanSpawnZone(1));
        CollectionAssert.AreEqual(new[]{BeatKind.Move,BeatKind.Capture},b.TakeBeats().Select(e=>e.kind));
        RiverbendFixture.Round(b);Assert.AreEqual(17,b.Conquest.tickets[0]);Assert.IsTrue(b.CanSpawnZone(1));
        var cell=bridge.spawns.First(p=>b.DeploymentBlock(p)=="");
        Assert.IsNotNull(b.DeployInfantry(Engagement.LineInfantry,cell));Assert.IsTrue(b.SkillReady(scout));
    }

    [Test] public void ContestedZoneRetainsFlagAndRejectsDeploymentWithoutPayment()
    {
        var b=RiverbendFixture.Start();var bridge=b.ConquestLayout.zones[1];
        var scout=b.DeployInfantry(Engagement.ScoutInfantry,b.ConquestLayout.zones[0].center);
        b.Move(scout,bridge.center);RiverbendFixture.Round(b);
        var foe=b.Units.First(u=>u.enemy&&u.facility<0);foe.cell=bridge.cells[1];
        Assert.IsTrue(b.Contested(1));Assert.AreEqual(0,b.SiteOwner(1));
        Assert.IsNull(b.DeployInfantry(Engagement.LineInfantry,bridge.spawns[1]));
        Assert.AreEqual(17,b.Conquest.tickets[0]);Assert.IsFalse(b.Conquest.deployed);
        Assert.IsNotNull(b.FirstHomeSpawn());
        foe.cell=b.ConquestLayout.starts[1][0];Assert.IsTrue(b.CanSpawnZone(1));
    }

    [Test] public void CapacityCountsRosterAndCrewOnceAndRejectsSecondDeployment()
    {
        var b=RiverbendFixture.Start();var f=b.ConquestLayout.facilities[0];
        var driver=b.DeployInfantry(Engagement.LineInfantry,f.entry);var tank=b.At(f.pad);
        Assert.IsTrue(b.Board(driver,tank));Assert.AreEqual(3,b.ArmySize(0));
        Assert.IsNull(b.DeployInfantry(Engagement.LineInfantry,b.ConquestLayout.homes[0][0]));
        while(b.ArmySize(0)<6){RiverbendFixture.Round(b);Assert.NotNull(b.DeployInfantry(Engagement.LineInfantry,b.FirstHomeSpawn().Value));}
        RiverbendFixture.Round(b);int balance=b.Conquest.tickets[0];
        Assert.IsNull(b.DeployInfantry(Engagement.LineInfantry,b.ConquestLayout.homes[0][0]));
        Assert.AreEqual(balance,b.Conquest.tickets[0]);Assert.IsFalse(b.Conquest.deployed);
    }

    [Test] public void BuyingLastTicketAndLosingItAtRoundEndHaveDifferentOutcomes()
    {
        var b=RiverbendFixture.Start();b.Conquest.tickets[0]=1;
        Assert.NotNull(b.DeployInfantry(Engagement.LineInfantry,b.FirstHomeSpawn().Value));
        Assert.IsTrue(b.Conquest.lastStand[0]);RiverbendFixture.Round(b);Assert.AreEqual(BattleState.Player,b.State);
        b.Conquest.owners[1]=1;RiverbendFixture.Round(b);Assert.AreEqual(BattleState.Lost,b.State);
        b=RiverbendFixture.Start();b.Conquest.tickets[0]=1;b.Conquest.owners[1]=1;
        RiverbendFixture.Round(b);Assert.AreEqual(BattleState.Lost,b.State);Assert.IsFalse(b.Conquest.lastStand[0]);
    }

    [TestCase(true)] [TestCase(false)] public void WipeOnlyEndsTheSideAlreadyInLastStand(bool lastStand)
    {
        var b=RiverbendFixture.Start();var pos=new Vector2Int(4,4);
        foreach(var t in b.Units.Where(u=>u.enemy && u.facility<0))t.hp=0;
        var target=RiverbendFixture.Ground(b,1,0,new Vector2Int(4,5));target.hp=1;
        var gun=b.Units[1];gun.cell=pos;b.Conquest.lastStand[1]=lastStand;b.Conquest.tickets[1]=lastStand?0:5;
        Assert.IsTrue(b.Fire(gun,target));
        if(lastStand)Assert.AreEqual(BattleState.Won,b.State);
        else {Assert.IsTrue(b.EndPlayer());Assert.AreEqual(1,b.ArmySize(1));}
    }
}
