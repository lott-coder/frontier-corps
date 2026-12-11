using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Frontier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ConquestPlayTests
{
    private FrontierGame app;
    [SetUp] public void ClearBefore()=>ConquestSave.Clear();
    [TearDown] public void ClearAfter()=>ConquestSave.Clear();

    private static void Pointer(GameObject expected,Vector2 local)
    {
        Canvas.ForceUpdateCanvases();
        var rect=(RectTransform)expected.transform;
        var data=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(local))};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);
        Assert.IsNotEmpty(hits,expected.name);
        Assert.AreSame(expected,ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler),expected.name);
    }
    private IEnumerator Click(string id)
    {
        yield return null;
        var o=GameObject.Find(id);Assert.NotNull(o,id);Assert.IsTrue(o.GetComponent<Button>().IsInteractable(),id);
        Pointer(o,((RectTransform)o.transform).rect.center);
        yield return null;
    }
    private IEnumerator Pick(Vector2Int cell)
    {
        yield return null;
        var board=GameObject.Find("Hex orders");
        Assert.IsNotNull(board);var p=app.Map.Points[cell];Pointer(board,new Vector2(p.x,-p.y));
        yield return null;
    }
    private IEnumerator Idle()
    {
        float deadline=Time.realtimeSinceStartup+45;
        while(app.IsAnimating && Time.realtimeSinceStartup<deadline)yield return null;
        Assert.IsFalse(app.IsAnimating);
    }
    private IEnumerator Enter()
    {
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Click("Continue");yield return Click("ConquestEntry");yield return Click("ConquestStart");
        yield return Idle();
    }

    [UnityTest] public IEnumerator RosterSkillAnimationMenuAndResumeUseCampaignBattleControls()
    {
        var corps=CorpsCampaign.New();var platoon=corps.roster[1];platoon.xp=2;platoon.kit=1;platoon.equipped="cover";platoon.hp=7;
        CorpsSave.Write(corps);string before=JsonUtility.ToJson(CorpsSave.Load());
        yield return Enter();var battle=app.Battle;var tank=battle.Units.Find(u=>u.id==platoon.id);
        Assert.AreEqual(7,tank.hp);Assert.AreEqual(1,tank.rank);Assert.AreEqual("cover",tank.Skill.id);
        Assert.AreSame(app.Map.Picture,GameObject.Find("Battlefield").GetComponent<RawImage>().texture);
        Assert.AreSame(battle,GameObject.Find("Hex orders").GetComponent<HexOrders>().Battle);
        yield return Pick(tank.cell);yield return Click("InspectUnit");
        Assert.IsTrue(GameObject.Find("Field dossier").GetComponentsInChildren<Text>().Any(t=>t.text.Contains("协同掩护")));
        yield return Click("CloseUnit");yield return Click("CastSkill");yield return Pick(tank.cell);
        Assert.IsTrue(app.IsAnimating);
        float deadline=Time.realtimeSinceStartup+4;
        while(!GameObject.Find("Skill dispatch") && app.IsAnimating && Time.realtimeSinceStartup<deadline)yield return null;
        Assert.NotNull(GameObject.Find("Skill dispatch"),"共用的技能播报");
        Assert.IsTrue(UnityEngine.Object.FindObjectsOfType<FieldStrip>().Any(strip=>
            strip.GetComponent<RawImage>().texture?.name=="ShieldFX"),"共用的护盾动画序列");
        yield return Idle();Assert.AreEqual(4,tank.shield);Assert.AreEqual(3,tank.readyRound);Assert.IsTrue(tank.fired);
        yield return Click("BattleLog");Assert.NotNull(GameObject.Find("Battle ledger"));yield return Click("CloseLog");
        yield return Click("FieldMenu");yield return Click("Suspend");
        yield return SceneManager.LoadSceneAsync(0);yield return null;app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Click("Continue");battle=app.Battle;tank=battle.Units.Single(u=>u.id==platoon.id);
        Assert.AreEqual(4,tank.shield);Assert.AreEqual(3,tank.readyRound);yield return Pick(tank.cell);
        Assert.IsFalse(GameObject.Find("CastSkill").GetComponent<Button>().interactable);
        string shot=Environment.GetEnvironmentVariable("FRONTIER_CONQUEST_EVIDENCE");
        if(!string.IsNullOrEmpty(shot))CaptureBoard(shot);
        yield return Click("EndTurn");yield return Idle();Assert.AreEqual(2,battle.Round);
        Assert.AreEqual(0,tank.shield);Assert.AreEqual(3,tank.readyRound);
        Assert.AreEqual(before,JsonUtility.ToJson(CorpsSave.Load()));
    }

    [UnityTest] public IEnumerator ReinforcementCapturesFlagAndBoardsUsingTheSharedHexBoard()
    {
        CorpsSave.Write(CorpsCampaign.New());yield return Enter();
        var b=app.Battle;var f=b.ConquestLayout.facilities[0];
        yield return Click("ConquestActions");yield return Click("ConquestScout");
        yield return Click("ConquestActions");Assert.AreEqual(18,b.Conquest.tickets[0]);
        yield return Click("ConquestActions");yield return Click("ConquestScout");yield return Pick(f.entry);yield return Idle();
        var scout=b.At(f.entry);Assert.AreEqual(Engagement.ScoutInfantry,scout.kind);
        var bridge=b.ConquestLayout.zones[1].center;yield return Pick(bridge);
        Assert.IsTrue(app.IsAnimating);yield return Idle();Assert.AreEqual(0,b.SiteOwner(1));
        yield return Click("ConquestFlag1");Assert.IsTrue(GameObject.Find("Frontier desk").GetComponentsInChildren<Text>().Any(t=>t.text.Contains("下个己方回合可用")));
        yield return Click("EndTurn");yield return Idle();
        yield return Click("ConquestActions");yield return Click("ConquestLine");yield return Pick(f.entry);yield return Idle();
        var driver=b.At(f.entry);var tank=b.At(f.pad);yield return Click("ConquestActions");yield return Click("ConquestBoardVehicle"+tank.id);yield return Idle();
        Assert.AreEqual(driver.id,tank.driverId);Assert.AreEqual(tank.id,driver.mountId);
        Assert.IsFalse(GameObject.Find("CastSkill").GetComponent<Button>().interactable);
        yield return Click("FieldMenu");yield return Click("ConquestSuspend");yield return Click("ConquestEntry");yield return Click("ConquestStart");
        Assert.AreEqual(driver.id,app.Battle.At(f.pad).driverId);Assert.IsNull(app.Battle.At(f.entry));
    }

    [UnityTest] public IEnumerator LastStandResultUsesTheCommonDebriefAndPreservesCampaign()
    {
        var c=CorpsCampaign.New();CorpsSave.Write(c);var b=RiverbendFixture.Start(c);
        b.Conquest.tickets[0]=1;b.Conquest.owners[1]=1;ConquestSave.Write(b);
        yield return Enter();b=app.Battle;yield return Click("ConquestActions");yield return Click("ConquestLine");
        yield return Pick(b.FirstHomeSpawn().Value);yield return Idle();Assert.IsTrue(b.Conquest.lastStand[0]);
        yield return Click("EndTurn");yield return Idle();Assert.AreEqual(BattleState.Lost,b.State);
        Assert.NotNull(GameObject.Find("ReturnHQ"));yield return Click("ReturnHQ");
        Assert.NotNull(GameObject.Find("CampaignMap"));Assert.IsNull(ConquestSave.Load());Assert.AreEqual(0,CorpsSave.Load().completed);
    }

    [UnityTest] public IEnumerator CampaignGunMovesFiresAndWinsThroughTheNormalFieldAndDebrief()
    {
        var corps=CorpsCampaign.New();Assert.IsTrue(corps.Recruit());CorpsSave.Write(corps);
        string campaign=JsonUtility.ToJson(CorpsSave.Load());
        var setup=RiverbendFixture.Start(corps);
        var gun=setup.Units.Single(u=>u.kind==2);
        gun.cell=new Vector2Int(3,4);
        var target=setup.Units.First(u=>u.enemy && u.facility<0);
        foreach(var u in setup.Units.Where(u=>u.enemy && u.facility<0))u.hp=0;
        target.hp=1;target.cell=new Vector2Int(6,4);
        setup.Conquest.tickets[1]=0;setup.Conquest.lastStand[1]=true;ConquestSave.Write(setup);
        yield return Enter();
        var destination=new Vector2Int(4,4);
        yield return Pick(gun.cell);yield return Pick(destination);
        Assert.IsTrue(app.IsAnimating);
        var token=GameObject.Find("Counter "+gun.id).GetComponent<RectTransform>();
        var first=token.anchoredPosition;bool advanced=false;
        while(app.IsAnimating){advanced|=token && Vector2.Distance(token.anchoredPosition,first)>1;yield return null;}
        Assert.IsTrue(advanced,"同一枚部队棋子沿路径播放位移");
        yield return Pick(target.cell);
        bool projectile=false,impact=false;
        while(app.IsAnimating)
        {
            projectile|=GameObject.Find("Shot")!=null;
            impact|=UnityEngine.Object.FindObjectsOfType<FieldStrip>().Any(f=>f.GetComponent<RawImage>().texture?.name=="Impact");
            yield return null;
        }
        Assert.IsTrue(projectile && impact,"共用弹道与命中序列");
        Assert.AreEqual(BattleState.Won,app.Battle.State);Assert.NotNull(GameObject.Find("ReturnHQ"));
        yield return Click("ReturnHQ");Assert.IsNull(ConquestSave.Load());
        Assert.AreEqual(campaign,JsonUtility.ToJson(CorpsSave.Load()));
    }

    [UnityTest] public IEnumerator AirLayerSelectsAircraftAboveAllyAndUsesSharedAttackOnGroundTarget()
    {
        var corps=CorpsCampaign.New();CorpsSave.Write(corps);
        var b=RiverbendFixture.Start(corps);var center=b.ConquestLayout.zones[1].center;
        var plane=b.Units.Single(u=>u.facility==1);
        var pilot=RiverbendFixture.Ground(b,0,Engagement.LineInfantry,center);
        plane.airborne=true;plane.cell=center;plane.driverId=pilot.id;pilot.mountId=plane.id;
        var ally=b.Units[0];ally.cell=center;
        var target=b.Units.Single(u=>u.enemy && u.kind==Engagement.Tank && u.facility<0);
        target.cell=new Vector2Int(9,6);int before=target.hp;ConquestSave.Write(b);
        yield return Enter();yield return Pick(center);
        Assert.IsTrue(GameObject.Find("Unit orders").GetComponentsInChildren<Text>().Any(t=>t.text==ally.Name));
        yield return Click("ConquestLayer");
        Assert.IsTrue(GameObject.Find("Unit orders").GetComponentsInChildren<Text>().Any(t=>t.text==plane.Name));
        yield return Pick(target.cell);yield return Idle();b=app.Battle;
        Assert.Less(b.At(target.cell).hp,before);Assert.IsTrue(b.At(center,true).fired);
        Assert.AreEqual(ally.hp,b.At(center).hp);
        foreach(var id in new[]{Engagement.LineInfantry,Engagement.ScoutInfantry,Engagement.Fighter})
            Assert.IsNotNull(Resources.Load<AudioClip>("CorpsSound/"+CombatRules.Unit(id).moveClip),"地图兵种使用现有行军音效");
    }

    [Test] public void EnemyCheckpointRestoresNextActorAndNeverChargesOrRefillsTwice()
    {
        var b=RiverbendFixture.Start();b.EndPlayer();b.StepEnemy();ConquestSave.Write(b);
        var copy=RiverbendFixture.Start();copy.RestoreConquest(ConquestSave.Load());Assert.AreEqual(b.NextEnemy,copy.NextEnemy);
        while(b.State==BattleState.Enemy)b.StepEnemy();while(copy.State==BattleState.Enemy)copy.StepEnemy();
        ConquestSave.Write(b);string state=JsonUtility.ToJson(ConquestSave.Load());
        ConquestSave.Write(copy);Assert.AreEqual(state,JsonUtility.ToJson(ConquestSave.Load()));
        bool flew=false,mounted=false;
        for(int i=0;i<40 && b.State==BattleState.Player;i++)
        {
            b.EndPlayer();while(b.State==BattleState.Enemy)b.StepEnemy();
            flew|=b.Units.Any(u=>u.enemy&&u.airborne);mounted|=b.Units.Any(u=>u.enemy&&u.facility>=0&&u.kind==Engagement.Tank&&u.driverId>=0);
        }
        Assert.AreEqual(BattleState.Lost,b.State);Assert.IsTrue(flew && mounted,"AI should crew facilities while contesting flags");
    }

    [Test] public void PriorSaveMigratesDriverLastStandAndFacilityTimerToSharedCounters()
    {
        string json=@"{""version"":1,""mapId"":""riverbend-v1"",""round"":4,""turn"":0,""winner"":-1,""nextId"":9,
            ""tickets"":[0,8],""lastStand"":[true,false],""deployed"":true,""owners"":[0,-1,1],""spawnReady"":[true,false,false],
            ""facilityTimers"":[2,-1,0,1],""history"":[""已起飞""],
            ""troops"":[{""id"":1,""side"":0,""kind"":1,""hp"":3,""pos"":{""x"":8,""y"":6},""vehicleId"":6,""moved"":true}],
            ""vehicles"":[{""id"":6,""facility"":1,""driverId"":1,""hp"":4,""kind"":1,""airborne"":true,""pos"":{""x"":8,""y"":6}}]}";
        var migrated=ConquestSave.Read(json);Assert.NotNull(migrated);
        var b=RiverbendFixture.Start();b.RestoreConquest(migrated);
        var plane=b.At(new Vector2Int(8,6),true);Assert.AreEqual(4,plane.hp);Assert.AreEqual(1,plane.driverId);Assert.IsTrue(plane.moved);
        Assert.AreEqual(3,b.Units.Single(u=>u.id==1).hp);Assert.IsTrue(b.Conquest.lastStand[0]);
        Assert.AreEqual(2,b.Conquest.facilityTimers[0]);Assert.AreEqual(4,b.Round);Assert.IsTrue(b.Conquest.deployed);
        ConquestSave.Write(b);Assert.AreEqual(2,ConquestSave.Load().version);
        Assert.IsNull(ConquestSave.Read(json.Replace(@"""driverId"":1",@"""driverId"":8")));
    }
    // The headless test window does not present an overlay framebuffer. Render the live canvas
    // through a temporary camera at its reference resolution to retain the actual UI evidence.
    private static void CaptureBoard(string destination)
    {
        var canvas = GameObject.Find("Hex orders").GetComponentInParent<Canvas>().rootCanvas;
        var camera = new GameObject("Conquest evidence camera",typeof(Camera)).GetComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var target = RenderTexture.GetTemporary(1440,810,24);
        var previous = RenderTexture.active;
        var pixels = new Texture2D(1440,810,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1440,810),0,0);
            pixels.Apply();
            System.IO.File.WriteAllBytes(destination,pixels.EncodeToPNG());
        }
        finally
        {
            canvas.worldCamera = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
            UnityEngine.Object.Destroy(camera.gameObject);
        }
    }


}
