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

public sealed class CorpsPlayTests
{
    private FrontierGame app;
    [UnitySetUp] public IEnumerator Open()
    {
        CorpsSave.Write(CorpsCampaign.New());
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        Assert.AreEqual("FrontierCommand",SceneManager.GetActiveScene().name);
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();Assert.NotNull(app);
        yield return Press("Continue");
    }
    private static IEnumerator Press(string id)
    {
        yield return Rendered(id);
        var obj=GameObject.Find(id);Assert.NotNull(obj,id);
        Assert.IsTrue(obj.GetComponent<Button>().IsInteractable(),id);
        var game=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        bool resuming=id=="Continue" && game.Corps.sortie!=null && game.Corps.sortie.stage==0;
        var rect=(RectTransform)obj.transform;
        Pointer(rect,rect.rect.center,obj);
        if(id=="Deploy" || id=="Retry" || resuming)
        {
            float timeout=Time.realtimeSinceStartup+20;
            while(!GameObject.Find("Hex orders") && !GameObject.Find("ReturnHQ") && Time.realtimeSinceStartup<timeout)
                yield return null;
        }
    }
    private static IEnumerator Rendered(string id)
    {
        float limit=Time.realtimeSinceStartup+3;
        do
        {
            yield return null;Canvas.ForceUpdateCanvases();
            var obj=GameObject.Find(id);
            if(obj!=null && obj.TryGetComponent<Graphic>(out var graphic) && graphic.depth>=0)yield break;
        }
        while(Time.realtimeSinceStartup<limit);
        Assert.Fail("UI did not render "+id);
    }
    private static void Pointer(RectTransform rect,Vector2 local,GameObject expected)
    {
        var e=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(local))};
        var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(e,hits);Assert.IsNotEmpty(hits,expected.name);
        Assert.AreSame(expected,ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,e,ExecuteEvents.pointerClickHandler));
    }
    private IEnumerator Pick(Vector2Int p)
    {
        yield return Rendered("Hex orders");var o=GameObject.Find("Hex orders");Assert.NotNull(o,"hex click "+p);
        var flags=(bool[])app.Battle.Flags.Clone();
        var pixel=app.Map.Points[p];Pointer((RectTransform)o.transform,new Vector2(pixel.x,-pixel.y),o);
        yield return null;float timeout=Time.realtimeSinceStartup+7;
        int captured=Array.FindIndex(Enumerable.Range(0,flags.Length).ToArray(),i=>flags[i]!=app.Battle.Flags[i]);
        bool banner=false,raised=false;
        while(app.IsAnimating&&Time.realtimeSinceStartup<timeout)
        {
            if(captured>=0 && GameObject.Find("Capture dispatch"))
            {
                banner=true;var flag=GameObject.Find("Standard "+captured).GetComponent<RawImage>();
                if(flag.texture.name==(app.Battle.Flags[captured]?"FriendlyFlag":"HostileFlag"))raised=true;
            }
            yield return null;
        }
        Assert.IsFalse(app.IsAnimating);
        if(captured>=0){Assert.IsTrue(banner,"Capture announcement missing");Assert.IsTrue(raised,"Raised standard missing");}
    }
    [UnityTest] public IEnumerator RosterPersistsAndWithdrawRestoresDeparture()
    {
        yield return Press("Roster");yield return Press("Recruit2");
        Assert.AreEqual(30,app.Corps.credits);Assert.AreEqual(3,app.Corps.InLine);
        yield return Press("Reserve0");yield return Press("BackStaff");
        yield return Press("Deploy");Assert.AreEqual(2,app.Battle.Units.Count(u=>!u.enemy));
        yield return Press("FieldMenu");yield return Press("Abandon");yield return Press("Cancel");Assert.NotNull(app.Battle);
        yield return Press("FieldMenu");yield return Press("Abandon");yield return Press("Confirm");
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();Assert.AreEqual(3,app.Corps.roster.Count);Assert.AreEqual(2,app.Corps.InLine);Assert.AreEqual(30,app.Corps.credits);
        yield return Press("Reset");yield return Press("Confirm");Assert.AreEqual(100,app.Corps.credits);
    }
    [UnityTest] public IEnumerator TwoChaptersSixOperationsAndReplay()
    {
        yield return Press("Roster");yield return Press("Recruit2");yield return Press("BackStaff");
        for(int stage=0;stage<app.Orders.Length;stage++)
        {
            yield return Press("Deploy");var b=app.Battle;Assert.AreEqual(stage,b.Stage);
            if(stage==0)
            {
                var terrainCamera=GameObject.Find("Terrain camera").GetComponent<Camera>();
                Assert.IsTrue(terrainCamera.orthographic);
                Assert.IsFalse(terrainCamera.enabled);
                Assert.AreSame(app.Map.Picture,terrainCamera.targetTexture);
                Assert.AreEqual("Operation tilemap",app.Map.Picture.name);
                var greybridge=GameObject.Find("Campaign terrain • Greybridge");
                Assert.NotNull(greybridge);
                Assert.IsTrue(greybridge.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapRenderer>(true).Any(renderer=>renderer.enabled));
            }
            Assert.Greater(b.Field.Count,45);Assert.Greater(app.Map.HalfWidth,20);Assert.Greater(app.Map.HalfHeight,15);
            Assert.NotNull(GameObject.Find("Hex orders").GetComponent<CanvasRenderer>());
            var cells=new HashSet<Vector2Int>();
            for(int site=0;site<b.Flags.Length;site++)
            {
                var objective=b.Order.flags[site];
                var area=objective.Cells.ToArray();
                Assert.AreEqual(3,area.Length,objective.name);
                foreach(var p in area)
                {
                    Assert.IsTrue(cells.Add(p),objective.name);Assert.AreEqual(site,b.DistrictAt(p));
                    Assert.AreNotEqual(Land.Water,b.Field[p]);Assert.LessOrEqual(Engagement.Distance(p,objective.Cell),1);
                }
                var strength=b.DistrictStrength(site);
                StringAssert.Contains($"我 {strength.friendly} · 敌 {strength.enemy}",GameObject.Find("Objective "+objective.name).GetComponentInChildren<Text>().text);
            }
            Assert.IsTrue(b.Units.Any(u=>u.enemy && u.assignedSite<0 && b.DistrictAt(u.cell)<0),b.Order.title);
            yield return WinViaOrders(b);
            Assert.AreEqual(BattleState.Won,b.State,b.Order.title+" / "+b.Report+" / "+string.Join(",",b.Units.Select(u=>u.cell+"="+u.hp)));
            Assert.AreEqual(stage+1,CorpsSave.Load().completed);
            int paid=app.Corps.credits;Assert.IsFalse(app.Corps.Settle(b));Assert.AreEqual(paid,app.Corps.credits);
            Assert.IsTrue(app.Corps.roster.Any(p=>p.Rank>0));
            yield return Press("ReturnHQ");yield return Press("Roster");
            if(stage==0)
            {
                var veteran=app.Corps.roster.First(unit=>unit.Rank>0);int money=app.Corps.credits;yield return Press("Refit"+veteran.id);yield return Press("Fit1");
                Assert.AreEqual(money-45,app.Corps.credits);Assert.AreEqual(1,veteran.kit);
            }
            foreach(var p in app.Corps.roster)
            {
                int price=app.Corps.RepairPrice(p);
                if(price>0 && price<=app.Corps.credits){int before=app.Corps.credits;yield return Press("Repair"+p.id);Assert.AreEqual(before-price,app.Corps.credits);Assert.AreEqual(p.MaxHp,p.hp);}
            }
            yield return Press("BackStaff");
        }
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();Assert.AreEqual(6,app.Corps.completed);
        Assert.IsTrue(app.Corps.records.All(r=>r.stars>=1));yield return Press("Continue");
        yield return Press("CampaignMap");yield return Press("Chapter0");yield return Press("Order0");yield return Press("Deploy");Assert.IsTrue(app.Battle.Replay);
        var practice=app.Battle;int purse=app.Corps.credits;int xp=app.Corps.roster.Sum(p=>p.xp);
        yield return WinViaOrders(practice);
        Assert.AreEqual(BattleState.Won,practice.State);Assert.AreEqual(purse,app.Corps.credits);Assert.AreEqual(xp,app.Corps.roster.Sum(p=>p.xp));
    }
    private IEnumerator WinViaOrders(Engagement b)
    {
            var all=b.Units.Where(u=>!u.enemy).ToList();
            for(int lap=0;lap<b.Order.limit && b.State==BattleState.Player;lap++)
            {
                foreach(var u in all.Where(c=>c.hp>0).OrderBy(c=>c.IsConvoy).ThenByDescending(c=>c.kind).ToList())
                {
                    if(b.State!=BattleState.Player)break;
                    yield return Pick(u.cell);
                    var foes=b.Units.Where(e=>e.enemy&&e.hp>0).ToArray();
                    if(u.IsConvoy && lap<4 && foes.Any(e=>e.hp>0))continue;
                    var depot=b.Order.flags[0].Cell;
                    var goals=u.IsConvoy?new[]{depot}:b.Order.flags
                        .Where((f,i)=>!b.Flags[i] || b.Order.mode=="hold" || b.Order.mode=="escort")
                        .SelectMany(f=>f.Cells).ToArray();
                    var reach=b.Reach(u).Keys.Append(u.cell);var routes=b.CostsTo(u,goals);
                    int Score(Vector2Int p)
                    {
                        int range=u.Type.range;var targets=foes.Where(e=>Engagement.Distance(e.cell,p)<=range).ToArray();
                        int goal=goals.Length==0?0:routes.TryGetValue(p,out var routeCost)?routeCost:50+goals.Min(g=>Engagement.Distance(g,p));
                        int value=-goal*18;
                        if(goals.Contains(p))value+=400;
                        if(b.Order.mode=="escort"&&!u.IsConvoy && p==depot)value-=1000;
                        if(targets.Length>0)value+=35+targets.Max(t=>t.hp<=b.Damage(u,t)?35:0);
                        if(b.Order.mode=="hold"){value-=12*Engagement.Distance(p,b.Order.flags[0].Cell);if(p==b.Order.flags[0].Cell)value+=110;}
                        return value;
                    }
                    var dest=reach.OrderByDescending(Score).ThenBy(p=>Engagement.Distance(p,u.cell)).First();
                    if(dest!=u.cell){yield return Pick(dest);Assert.AreEqual(dest,u.cell);}
                    if(b.State!=BattleState.Player)break;
                    var victim=foes.Where(e=>b.CanFire(u,e)).OrderByDescending(e=>goals.Contains(e.cell)).ThenBy(e=>e.hp).FirstOrDefault();
                    if(victim!=null){int hp=victim.hp;yield return Pick(victim.cell);Assert.Less(victim.hp,hp);}
                }
                if(b.State==BattleState.Player)
                {
                    yield return Press("EndTurn");float deadline=Time.realtimeSinceStartup+18;
                    while((b.State==BattleState.Enemy||app.IsAnimating) && Time.realtimeSinceStartup<deadline)yield return null;
                    Assert.AreNotEqual(BattleState.Enemy,b.State);
                    foreach(var patrol in b.Units.Where(unit=>unit.enemy&&unit.hp>0&&unit.assignedSite<0))
                        Assert.AreEqual(-1,b.DistrictAt(patrol.cell),b.Order.title+" 外围巡逻");
                }
            }
    }
    [UnityTest] public IEnumerator GreybridgePatrolInterceptsOutsideWhileGarrisonHoldsTown()
    {
        yield return Press("Deploy");
        var b=app.Battle;
        var patrol=b.Units.Single(u=>u.enemy&&u.assignedSite<0);
        var guard=b.Units.Single(u=>u.enemy&&u.assignedSite==0);
        Assert.AreEqual(Land.Road,b.Field[patrol.cell]);
        var allies=b.Units.Where(u=>!u.enemy).ToArray();
        int initialDistance=allies.Min(u=>Engagement.Distance(patrol.cell,u.cell));
        yield return Press("EndTurn");
        float deadline=Time.realtimeSinceStartup+18;
        while(app.IsAnimating && Time.realtimeSinceStartup<deadline)yield return null;
        Assert.IsFalse(app.IsAnimating);Assert.AreEqual(BattleState.Player,b.State);
        Assert.AreEqual(-1,b.DistrictAt(patrol.cell));
        Assert.AreEqual(0,b.DistrictAt(guard.cell));
        Assert.Less(allies.Min(u=>Engagement.Distance(patrol.cell,u.cell)),initialDistance);
        Assert.IsTrue(allies.Any(u=>u.hp<u.max || u.mark>0),"Patrol must engage on the approach");
        Assert.AreEqual((0,1),b.DistrictStrength());
        yield return WinViaOrders(b);
        Assert.AreEqual(BattleState.Won,b.State,"The starting pair can still take the town after an interception");
    }

    [UnityTest] public IEnumerator GreybridgeShowsTieThenWinsWithTwoUnitsWhilePatrolIsAlive()
    {
        yield return Press("Deploy");
        // Resume one move from town, with both enemies at their real deployment positions.
        var checkpoint=CorpsSave.Load();
        checkpoint.sortie.counters[0].x=5;checkpoint.sortie.counters[0].y=4;
        checkpoint.sortie.counters[1].x=5;checkpoint.sortie.counters[1].y=3;
        CorpsSave.Write(checkpoint);
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();yield return Press("Continue");
        yield return Pick(app.Battle.Units[0].cell);yield return Pick(new Vector2Int(6,4));
        Assert.AreEqual((1,1),app.Battle.DistrictStrength());Assert.IsFalse(app.Battle.Flags[0]);
        Assert.IsTrue(GameObject.Find("Hex orders").transform.root.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("我 1 · 敌 1")));
        yield return Press("FieldMenu");yield return Press("Suspend");yield return Press("Continue");
        Assert.AreEqual((1,1),app.Battle.DistrictStrength());Assert.IsFalse(app.Battle.Flags[0]);
        yield return Pick(app.Battle.Units[1].cell);yield return Pick(new Vector2Int(6,3));
        yield return Rendered("ReturnHQ");
        Assert.AreEqual((2,1),app.Battle.DistrictStrength());Assert.AreEqual(BattleState.Won,app.Battle.State);
        Assert.IsTrue(app.Battle.Units.Single(u=>u.enemy&&u.assignedSite<0).hp>0);Assert.AreEqual(1,CorpsSave.Load().completed);
    }

    [UnityTest] public IEnumerator LegacyGreybridgeMajoritySettlesOnContinue()
    {
        yield return Press("Deploy");
        var checkpoint=CorpsSave.Load();
        checkpoint.sortie.counters[0].x=6;checkpoint.sortie.counters[0].y=4;
        checkpoint.sortie.counters[1].x=6;checkpoint.sortie.counters[1].y=3;
        CorpsSave.Write(checkpoint);
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();yield return Press("Continue");
        yield return Rendered("ReturnHQ");
        Assert.AreEqual(BattleState.Won,app.Battle.State);
        var saved=CorpsSave.Load();Assert.IsNull(saved.sortie);Assert.AreEqual(1,saved.completed);Assert.AreEqual(190,saved.credits);
    }

    [UnityTest] public IEnumerator RestorePlayerAndEnemyCheckpoints()
    {
        yield return Press("Deploy");var u=app.Battle.Units[0];var next=app.Battle.Reach(u).Keys.First();
        yield return Pick(u.cell);yield return Pick(next);yield return Press("FieldMenu");yield return Press("Suspend");
        yield return SceneManager.LoadSceneAsync(0);yield return null;app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Press("Continue");Assert.AreEqual(next,app.Battle.Units[0].cell);Assert.IsTrue(app.Battle.Units[0].moved);
        yield return Press("EndTurn");Assert.IsTrue(CorpsSave.Load().sortie.enemyPhase);
        yield return SceneManager.LoadSceneAsync(0);yield return null;app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Press("Continue");float timeout=Time.realtimeSinceStartup+18;
        while(app.Battle.State==BattleState.Enemy && Time.realtimeSinceStartup<timeout)yield return null;
        Assert.AreEqual(2,app.Battle.Round);Assert.IsFalse(app.Battle.Units[0].moved);
    }

    [UnityTest] public IEnumerator SkillButtonTargetsAndPersistsArmorShield()
    {
        yield return Press("Deploy");
        var armor=app.Battle.Units.First(u=>u.kind==1&&!u.enemy);
        yield return Pick(armor.cell);yield return Press("CastSkill");
        yield return null;
        Assert.AreEqual(4,armor.shield);Assert.AreEqual(3,armor.readyRound);
        while(app.IsAnimating)yield return null;
        yield return Press("BattleLog");Assert.IsNotNull(GameObject.Find("Battle ledger"));yield return Press("CloseLog");
        yield return Press("FieldMenu");yield return Press("Suspend");yield return Press("Continue");
        armor=app.Battle.Units.First(u=>u.kind==1&&!u.enemy);
        Assert.AreEqual(4,armor.shield);Assert.IsTrue(armor.fired);
        var scout=app.Battle.Units.First(u=>u.kind==0&&!u.enemy);var opponent=app.Battle.Units.First(u=>u.enemy);
        var cell=app.Battle.Reach(scout).Keys.OrderBy(k=>Engagement.Distance(k,opponent.cell)).First();
        yield return Pick(scout.cell);yield return Pick(cell);yield return Press("CastSkill");yield return Pick(opponent.cell);
        Assert.AreEqual(2,opponent.mark);Assert.IsTrue(scout.fired);
    }

    [UnityTest] public IEnumerator VeteranChoosesDifferentSkillAndTrainsEngineer()
    {
        var c=CorpsCampaign.New();c.roster[1].xp=2;c.credits=240;CorpsSave.Write(c);
        yield return SceneManager.LoadSceneAsync(0);yield return null;app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Press("Continue");yield return Press("Roster");yield return Press("Recruit2");yield return Press("Recruit3");
        Assert.AreEqual(4,app.Corps.roster[3].kind);Assert.AreEqual("repair",app.Corps.roster[3].SkillId);
        yield return Press("Dossier1");yield return Press("EquipAlternate");yield return Press("BackDossier");
        Assert.AreEqual("cover",CorpsSave.Load().roster[1].SkillId);
        yield return Press("BackStaff");yield return Press("Deploy");var a=app.Battle.Units[1];var ally=app.Battle.Units[0];
        yield return Pick(a.cell);yield return Press("CastSkill");yield return Pick(ally.cell);
        Assert.AreEqual(4,ally.shield);Assert.AreEqual(0,a.shield);
    }

    [UnityTest] public IEnumerator CampaignMapAndContextOrders()
    {
        var key=Application.isEditor?"Frontier.Corps.v1."+Hash128.Compute(Application.dataPath):"Frontier.Corps.v1";
        PlayerPrefs.DeleteKey(key);
        yield return SceneManager.LoadSceneAsync(0);yield return null;
        app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Rendered("Continue");
        Assert.AreEqual("开始远征",GameObject.Find("Continue").GetComponentInChildren<Text>().text);
        Assert.IsNull(GameObject.Find("Reset"));
        yield return Press("Continue");
        yield return Rendered("CampaignMap");
        yield return Press("CampaignMap");
        yield return Rendered("Order0");
        yield return Press("Chapter1");
        yield return Press("Order5");
        var deploy=GameObject.Find("Deploy").GetComponent<Button>();
        Assert.IsFalse(deploy.IsInteractable(),"Later chapters must support preview without deployment");
        yield return Press("BackStaff");
        Assert.IsTrue(GameObject.Find("Deploy").GetComponent<Button>().IsInteractable());
        yield return Press("CampaignMap");
        yield return Press("Chapter0");
        yield return Press("Order0");
        yield return Press("Deploy");
        yield return Rendered("EndTurn");
        Assert.IsNull(GameObject.Find("Unit orders"));
        var unit=app.Battle.Units.First(u=>!u.enemy&&u.kind==1);
        yield return Pick(unit.cell);
        yield return Rendered("CastSkill");
        yield return Press("InspectUnit");
        yield return Press("CloseUnit");
        yield return Press("ClearUnit");
        Assert.IsNull(GameObject.Find("Unit orders"));
        yield return Press("EndTurn");
        Assert.IsNull(GameObject.Find("CastSkill"));
        float timeout=Time.realtimeSinceStartup+18;
        while(app.IsAnimating && Time.realtimeSinceStartup<timeout)yield return null;
        Assert.IsFalse(app.IsAnimating);
        Assert.IsNull(GameObject.Find("Unit orders"));
        yield return Press("FieldMenu");
        yield return Press("Suspend");
        yield return Press("Continue");
        Assert.AreEqual(2,app.Battle.Round);
        Assert.IsNull(GameObject.Find("Unit orders"));
    }

    [UnityTest] public IEnumerator LegacyCampaignAndSettings()
    {
        string key="Frontier.Corps.v1."+Hash128.Compute(Application.dataPath);
        PlayerPrefs.SetString(key,"{\"version\":1,\"completed\":3,\"credits\":176,\"roster\":[{\"id\":0,\"kind\":0,\"hp\":7,\"xp\":5,\"deployed\":true},{\"id\":1,\"kind\":1,\"hp\":11,\"xp\":2,\"deployed\":true}]}");
        yield return SceneManager.LoadSceneAsync(0);yield return null;app=UnityEngine.Object.FindObjectOfType<FrontierGame>();
        yield return Press("Manual");yield return Press("Guide2");yield return Press("Back");
        yield return Press("Settings");int speed=PlayerPrefs.GetInt("Frontier.Tempo",1);yield return Press("Tempo");
        Assert.AreEqual(3-speed,PlayerPrefs.GetInt("Frontier.Tempo",1));yield return Press("Tempo");yield return Press("Back");
        yield return Press("Continue");Assert.AreEqual(176,app.Corps.credits);Assert.AreEqual(7,app.Corps.roster[0].hp);
        yield return Press("Deploy");Assert.AreEqual(3,app.Battle.Stage);Assert.AreEqual("WillowFerry",app.Battle.Order.map);
    }
    [UnityTest] public IEnumerator DefeatCanRetryWithoutCampaignAward()
    {
        yield return Press("Deploy");var b=app.Battle;
        for(int i=0;i<b.Order.limit && b.State==BattleState.Player;i++)
        {
            yield return Press("EndTurn");float end=Time.realtimeSinceStartup+18;
            while((b.State==BattleState.Enemy||app.IsAnimating) && Time.realtimeSinceStartup<end)yield return null;
            Assert.AreNotEqual(BattleState.Enemy,b.State);
        }
        Assert.AreEqual(BattleState.Lost,b.State);Assert.AreEqual(0,app.Corps.completed);
        Assert.AreEqual(100,app.Corps.credits);yield return Press("Retry");Assert.AreEqual(1,app.Battle.Round);
    }
}
