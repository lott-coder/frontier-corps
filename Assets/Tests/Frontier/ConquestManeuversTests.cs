using System.Collections.Generic;
using System.Linq;
using Frontier;
using NUnit.Framework;
using UnityEngine;

public sealed class ConquestManeuversTests
{
    [Test] public void SameTankUsesIdenticalMovementDamageSkillAndActionEventsInBothModes()
    {
        var corps=CorpsCampaign.New();corps.roster[1].xp=2;corps.roster[1].kit=1;
        var river=RiverbendFixture.Start(corps);
        var op=river.ConquestLayout.Operation();op.mode="double";op.limit=12;
        foreach(var f in op.flags)f.approaches=f.approaches.Where(p=>river.Field[p.Cell]!=Land.Water).ToArray();
        var normal=new Engagement(op,0,corps,river.Field);
        var destination=new Vector2Int(5,4);
        foreach(var b in new[]{normal,river})
        {
            var tank=b.Units[1];tank.cell=new Vector2Int(4,4);var foe=b.Units.First(u=>u.enemy);foe.cell=new Vector2Int(6,4);
            Assert.IsTrue(b.Move(tank,destination));Assert.IsTrue(b.Fire(tank,foe));
        }
        var a=normal.Units[1];var c=river.Units[1];
        Assert.AreSame(a.Type,c.Type);Assert.AreSame(a.Skill,c.Skill);Assert.AreEqual(a.Mobility,c.Mobility);
        Assert.AreEqual(normal.Units.First(u=>u.enemy).hp,river.Units.First(u=>u.enemy).hp);
        var na=normal.TakeBeats().Where(e=>e.kind!=BeatKind.Capture).ToArray();
        var ra=river.TakeBeats().Where(e=>e.kind!=BeatKind.Capture).ToArray();
        CollectionAssert.AreEqual(new[]{BeatKind.Move,BeatKind.Attack},ra.Select(e=>e.kind));
        CollectionAssert.AreEqual(na[0].route,ra[0].route);Assert.AreEqual(na[1].lostHp,ra[1].lostHp);
        foreach(var b in new[]{normal,river})
        {
            b.EndPlayer();b.EndEnemy();var tank=b.Units[1];Assert.IsTrue(b.Cast(tank,tank));
            Assert.IsTrue(b.TakeBeats().Any(e=>e.kind==BeatKind.Skill && e.fx=="ShieldFX"));
        }
        Assert.AreEqual(a.shield,c.shield);Assert.AreEqual(a.readyRound,c.readyRound);
    }

    [Test] public void DifferentDriversRetainTankDurabilityAndEndTheirOwnActions()
    {
        var b=RiverbendFixture.Start();var f=b.ConquestLayout.facilities[0];var tank=b.At(f.pad);
        var first=b.DeployInfantry(Engagement.LineInfantry,f.entry);first.hp=2;tank.hp=4;
        Assert.IsTrue(b.Board(first,tank));Assert.IsFalse(first.OnField);Assert.IsFalse(b.SkillReady(tank));
        RiverbendFixture.Round(b);
        var second=b.DeployInfantry(Engagement.ScoutInfantry,f.entry);
        var exit=ConquestMap.Neighbors(tank.cell).First(p=>b.CanExit(tank,p));
        Assert.AreSame(first,b.ExitVehicle(tank,exit));Assert.AreEqual(2,first.hp);
        Assert.IsTrue(b.Board(second,tank));Assert.AreEqual(second.id,tank.driverId);Assert.AreEqual(4,tank.hp);
        Assert.IsTrue(first.fired && tank.fired);Assert.IsNull(b.ExitVehicle(tank,exit));
        for(int i=0;i<4;i++)RiverbendFixture.Round(b);
        Assert.AreEqual(1,b.Units.Count(u=>u.OnField && u.facility==tank.facility));
    }

    [Test] public void FighterFliesOverRiverAttacksThroughSharedFireAndReturnsSamePilot()
    {
        var b=RiverbendFixture.Start();var f=b.ConquestLayout.facilities[1];var plane=b.At(f.pad);
        var pilot=RiverbendFixture.Ground(b,0,Engagement.LineInfantry,f.entry);
        Assert.IsTrue(b.Board(pilot,plane));Assert.IsFalse(b.ToggleFlight(plane));
        RiverbendFixture.Round(b);Assert.IsTrue(b.ToggleFlight(plane));
        var bridge=b.ConquestLayout.zones[1].center;
        var hostile=b.Units.Single(u=>u.facility<0 && u.enemy && u.kind==Engagement.Tank);hostile.cell=bridge;
        Assert.IsTrue(b.Move(plane,bridge));Assert.AreSame(plane,b.At(bridge,true));Assert.AreSame(hostile,b.At(bridge));
        Assert.AreEqual((0,1),b.DistrictStrength(1));int hp=hostile.hp;
        Assert.AreSame(hostile,b.OrderTarget(bridge,false,plane,false));Assert.IsTrue(b.Fire(plane,hostile));
        Assert.Less(hostile.hp,hp);Assert.IsFalse(b.Fire(plane,hostile));Assert.AreEqual(bridge,pilot.cell);
        RiverbendFixture.Round(b);Assert.IsTrue(plane.airborne);Assert.IsTrue(b.Move(plane,f.pad));
        var blocker=RiverbendFixture.Ground(b,0,Engagement.LineInfantry,f.pad);
        Assert.IsFalse(b.ToggleFlight(plane));Assert.IsTrue(b.Move(blocker,f.entry));Assert.IsTrue(b.ToggleFlight(plane));
        var dest=ConquestMap.Neighbors(plane.cell).First(p=>b.Field.ContainsKey(p)&&b.At(p)==null);
        Assert.IsNull(b.ExitVehicle(plane,dest));RiverbendFixture.Round(b);
        Assert.AreSame(pilot,b.ExitVehicle(plane,dest));Assert.AreEqual(-1,plane.driverId);
    }

    [Test] public void DestroyedVehicleTakesDriverWithItAndOnlyRefillsOnceWhenPadClears()
    {
        var b=RiverbendFixture.Start();var f=b.ConquestLayout.facilities[2];var tank=b.At(f.pad);
        var driver=RiverbendFixture.Ground(b,1,Engagement.LineInfantry,f.pad);driver.mountId=tank.id;tank.driverId=driver.id;tank.hp=1;
        var attacker=b.Units[1];attacker.cell=new Vector2Int(13,5);
        Assert.IsTrue(b.Fire(attacker,tank));Assert.AreEqual(0,driver.hp);Assert.AreEqual(3,b.Conquest.facilityTimers[2]);
        Assert.AreEqual(18,b.Conquest.tickets[1]);attacker.cell=f.pad;
        for(int i=0;i<3;i++)RiverbendFixture.Round(b);
        Assert.IsFalse(b.Units.Any(u=>u.OnField&&u.facility==2));Assert.AreEqual(0,b.Conquest.facilityTimers[2]);
        ConquestSave.Write(b);
        var restored=RiverbendFixture.Start();restored.RestoreConquest(ConquestSave.Load());b=restored;
        ConquestSave.Clear();attacker=b.Units.Single(u=>u.id==attacker.id);
        attacker.cell=new Vector2Int(13,5);RiverbendFixture.Round(b);
        var replacement=b.At(f.pad);Assert.NotNull(replacement);Assert.IsTrue(replacement.EmptyVehicle);
        RiverbendFixture.Round(b);Assert.AreSame(replacement,b.At(f.pad));
    }

    [Test] public void FreshInfantryAndProtectedHomesUseTheSameRestrictionsForSkillsAndGuns()
    {
        var b=RiverbendFixture.Start();
        var p=b.DeployInfantry(Engagement.ScoutInfantry,b.ConquestLayout.zones[0].center);
        var enemy=b.Units.First(t=>t.enemy);enemy.cell=ConquestMap.Neighbors(p.cell).First(c=>b.At(c)==null);
        Assert.IsFalse(b.CanFire(p,enemy));Assert.IsFalse(b.CanCast(p,enemy));
        enemy.cell=b.ConquestLayout.starts[1][0];p.cell=new Vector2Int(14,6);p.fresh=false;
        Assert.IsFalse(b.CanFire(p,enemy));Assert.IsFalse(b.CanCast(p,enemy));Assert.IsFalse(b.Move(p,enemy.cell));
    }
}
