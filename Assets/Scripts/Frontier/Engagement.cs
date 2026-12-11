using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public enum Land { Plain,Road,Rough,Water }
    public enum BattleState { Player,Enemy,Won,Lost }
    [Serializable] public sealed class Counter
    {
        public int id,kind,hp,max,rank,kit;
        public int readyRound,shield,mark,slow,slowUntil,facing=1;
        public UnitRule Type=>CombatRules.Unit(kind);
        public string equipped;
        public SkillRule Skill=>CombatRules.Skill(string.IsNullOrEmpty(equipped)?Type.skill:equipped);
        public bool IsConvoy => Type.delivery;
        public int Armor => UnitTraits.Evaluate(this,UnitQuery.Armor,0);
        public int Mobility => Math.Max(1,Type.move+(kit==1?1:0)-slow);
        public bool enemy,moved,fired;
        public int facility=-1,driverId=-1,mountId=-1;
        public bool airborne,fresh;
        public bool OnField => hp>0 && mountId<0;
        public bool EmptyVehicle => facility>=0 && driverId<0;
        public int assignedSite=-1;
        public Vector2Int cell;
        public string Name => Type.name;
        internal Counter Copy()=>(Counter)MemberwiseClone();
    }
    public sealed partial class Engagement
    {
        public readonly Operation Order;
        public readonly int Stage;
        public readonly bool Replay;
        public bool Settled {get;internal set;}
        public int NextEnemy {get;private set;}
        public bool Bonus => Order.mode=="hold"?Units.Count(u=>u.enemy && u.hp==0)>=2:Round<=Order.par;
        public bool AllReturned => Units.All(u=>u.enemy||u.hp>0);
        public int Stars => State==BattleState.Won?1+(Bonus?1:0)+(AllReturned?1:0):0;
        public readonly Dictionary<Vector2Int,Land> Field;
        public readonly List<Counter> Units=new List<Counter>();
        public readonly bool[] Flags;
        private readonly Dictionary<Vector2Int,int> districtCells=new Dictionary<Vector2Int,int>();
        public int Round {get;private set;}=1;
        public BattleState State {get;private set;}=BattleState.Player;
        public string Report {get;private set;}="选择蓝方部队，点击亮格移动或点击红框敌军交战。";
        public Engagement(Operation order,int stage,CorpsCampaign corps,Dictionary<Vector2Int,Land> tiles)
        {
            Order=order;Stage=stage;Replay=stage>=0&&stage<corps.completed;Field=tiles;Flags=new bool[order.flags.Length];
            if(order.mode=="conquest")Conquest=ConquestState.New(order.conquestLayout??throw new ArgumentException("征服关卡缺少据点与设施配置。"));
            for(int site=0;site<order.flags.Length;site++)
                foreach(var cell in order.flags[site].Cells)
                {
                    if(!tiles.TryGetValue(cell,out var ground)||(ground==Land.Water && Conquest==null))
                        throw new ArgumentException(order.flags[site].name+" 据点格不可通行："+cell);
                    districtCells.Add(cell,site);
                }
            int index=0;
            foreach(var p in corps.roster.Where(r=>r.deployed))
                Units.Add(new Counter{id=p.id,kind=p.kind,hp=p.hp,max=p.MaxHp,rank=p.Rank,kit=p.kit,equipped=p.SkillId,cell=order.spawns[index++].Cell});
            index=0;
            foreach(var f in order.foes)
                Units.Add(new Counter{id=100+index++,enemy=true,assignedSite=f.assault?0:DistrictAt(f.Cell),facing=-1,kind=f.kind,hp=CombatRules.Unit(f.kind).hp-2,max=CombatRules.Unit(f.kind).hp-2,cell=f.Cell});
            if(Conquest!=null){StartConquestMap();return;}
            if(Order.mode=="escort")Units.Add(new Counter{id=90,kind=Order.convoy.kind,hp=CombatRules.Unit(Order.convoy.kind).hp,max=CombatRules.Unit(Order.convoy.kind).hp,cell=Order.convoy.Cell});
            if(Order.mode=="hold")Flags[0]=true;
            for(int site=0;site<Flags.Length;site++)Flags[site]=DistrictOwner(site);
            foreach(var u in Units)
                if(!tiles.TryGetValue(u.cell,out var land)||land==Land.Water)throw new ArgumentException("部署格不可通行："+u.cell);
        }
        public Counter At(Vector2Int p,bool air=false) => Units.Find(u=>u.OnField && u.airborne==air && u.cell==p);
        public Counter OrderTarget(Vector2Int cell,bool air,Counter actor,bool skill)
        {
            var current=At(cell,air);
            if(current!=null || actor==null || !actor.airborne)return current;
            var other=At(cell,!air);
            return (skill?CanCast(actor,other):CanFire(actor,other))?other:null;
        }
        public int DistrictAt(Vector2Int cell)=>districtCells.TryGetValue(cell,out int site)?site:-1;
        public (int friendly,int enemy) DistrictStrength(int site=0)
        {
            int friendly=0,enemy=0;
            foreach(var unit in Units)
            {
                if(!unit.OnField || unit.EmptyVehicle || unit.Type.aircraft || DistrictAt(unit.cell)!=site)continue;
                if(unit.enemy)enemy++;else friendly++;
            }
            return (friendly,enemy);
        }
        private bool DistrictOwner(int site)
        {
            var strength=DistrictStrength(site);
            return strength.friendly==strength.enemy ? Flags[site] : strength.friendly>strength.enemy;
        }
        public static int Distance(Vector2Int a,Vector2Int b)
        {
            int aq=a.x-(a.y-(a.y&1))/2, bq=b.x-(b.y-(b.y&1))/2;
            int dq=aq-bq,dr=a.y-b.y;
            return (Math.Abs(dq)+Math.Abs(dr)+Math.Abs(dq+dr))/2;
        }
        private bool Active(Counter u) => u!=null && Units.Contains(u) && u.OnField && !u.EmptyVehicle &&
            (u.enemy ? State==BattleState.Enemy : State==BattleState.Player);
        private bool Traversable(Counter u,Vector2Int cell,out Land land)
        {
            if(!Field.TryGetValue(cell,out land))return false;
            if(Conquest!=null && !CanEnterHome(u,cell))return false;
            if(u.airborne){land=Land.Plain;return true;}
            return land!=Land.Water;
        }
        public Dictionary<Vector2Int,int> Reach(Counter u,Dictionary<Vector2Int,Vector2Int> previous=null)
        {
            var cost=new Dictionary<Vector2Int,int>();
            if(!Active(u)||u.moved||u.fired||(u.Type.aircraft&&!u.airborne))return cost;
            var queue=new Queue<Vector2Int>();cost[u.cell]=0;queue.Enqueue(u.cell);
            while(queue.Count>0)
            {
                var here=queue.Dequeue();
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                {
                    var to=here+new Vector2Int(x,y);
                    if(Distance(here,to)!=1 || !Traversable(u,to,out var land) || At(to,u.airborne)!=null)continue;
                    int next=cost[here]+UnitTraits.Evaluate(u,UnitQuery.TerrainCost,land==Land.Rough?2:1,land);
                    if(next>u.Mobility || (cost.TryGetValue(to,out int old)&&old<=next))continue;
                    cost[to]=next;if(previous!=null)previous[to]=here;queue.Enqueue(to);
                }
            }
            cost.Remove(u.cell);return cost;
        }
        // Reverse cost field for multi-turn routes. Occupied objectives may be approached;
        // every intermediate cell must be traversable by this particular unit.
        public Dictionary<Vector2Int,int> CostsTo(Counter actor,IEnumerable<Vector2Int> goals)
        {
            var cost=new Dictionary<Vector2Int,int>();var queue=new Queue<Vector2Int>();
            foreach(var goal in goals)
            {
                if(!Traversable(actor,goal,out _)||cost.ContainsKey(goal))continue;
                cost[goal]=0;queue.Enqueue(goal);
            }
            while(queue.Count>0)
            {
                var here=queue.Dequeue();var land=actor.airborne?Land.Plain:Field[here];
                int next=cost[here]+UnitTraits.Evaluate(actor,UnitQuery.TerrainCost,land==Land.Rough?2:1,land);
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                {
                    var cell=here+new Vector2Int(x,y);
                    if(Distance(here,cell)!=1||!Traversable(actor,cell,out _))continue;
                    var occupant=At(cell,actor.airborne);if(occupant!=null&&occupant!=actor)continue;
                    if(cost.TryGetValue(cell,out var prior)&&prior<=next)continue;
                    cost[cell]=next;queue.Enqueue(cell);
                }
            }
            return cost;
        }
        public bool Move(Counter u,Vector2Int to)
        {
            var previous=new Dictionary<Vector2Int,Vector2Int>();
            if(!Reach(u,previous).ContainsKey(to))return false;
            var path=new List<Vector2Int>{to};
            while(path[path.Count-1]!=u.cell)path.Add(previous[path[path.Count-1]]);
            path.Reverse();
            beats.Add(new FieldBeat{kind=BeatKind.Move,actor=u,from=u.cell,to=to,route=path});
            u.facing=Heading(path[path.Count-2],to);
            u.cell=to;u.moved=true;Report=u.IsConvoy?"补给车已就位。":u.Name+" 已就位，可向范围内的敌军发起一次攻击。";
            if(u.driverId>=0)Units.Find(t=>t.id==u.driverId).cell=to;
            FinishAction(u);return true;
        }
        private void FinishAction(Counter actor)
        {
            for(int site=0;site<Flags.Length;site++)
            {
                var strength=DistrictStrength(site);
                if(strength.friendly!=strength.enemy)SetOwner(site,strength.friendly>strength.enemy,actor);
            }
            Check();
        }
        private void SetOwner(int site,bool friendly,Counter actor)
        {
            if(SiteOwner(site)==(friendly?0:1))return;
            Flags[site]=friendly;
            if(Conquest!=null)SetConquestOwner(site,friendly);
            var flag=Order.flags[site];
            Report=flag.name+(friendly?" 已升起我方旗帜。":" 被敌方夺取。");
            Log(Report);
            beats.Add(new FieldBeat{kind=BeatKind.Capture,actor=actor,site=site,to=flag.Cell,caption=Report});
        }
        private int FirePower(Counter u)=>UnitTraits.Evaluate(u,UnitQuery.AttackPower,u.Type.power+u.rank);
        private int HitPower(Counter a,Counter t,int power)=>Math.Max(1,power+t.mark-Math.Max(0,t.Armor-UnitTraits.Evaluate(a,UnitQuery.Penetration,0))-(!t.airborne&&Field[t.cell]==Land.Rough?1:0));
        public int Damage(Counter u,Counter target)=>Math.Max(0,HitPower(u,target,FirePower(u))-target.shield);
        public bool CanFire(Counter u,Counter target)=>Active(u)&&u.Type.range>0&&!u.fired&&!u.fresh&&target!=null&&Units.Contains(target)&&target.OnField&&target.enemy!=u.enemy&&CanEngageLayer(u,target)&&Distance(u.cell,target.cell)<=u.Type.range;
        internal void Hit(Counter a,Counter t,int power)
        {
            int raw=HitPower(a,t,power),absorb=Math.Min(t.shield,raw),loss=Math.Min(t.hp,raw-absorb);
            t.shield-=absorb;t.hp-=loss;a.facing=Heading(a.cell,t.cell);
            if(t.hp==0 && t.facility>=0)DestroyMapVehicle(t);
            beats.Add(new FieldBeat{kind=BeatKind.Attack,actor=a,target=t,from=a.cell,to=t.cell,lostHp=loss,lostShield=absorb,remaining=t.hp});
            Report=(a.enemy?"敌方":"我方")+a.Name+" 命中"+t.Name+"，耐久 −"+loss+(absorb>0?"，护盾吸收 "+absorb:"")+(t.hp==0?"，目标退出战场。":"。");Log(Report);
        }
        public bool Fire(Counter u,Counter target)
        {
            if(!CanFire(u,target))return false;
            Hit(u,target,FirePower(u));u.moved=u.fired=true;FinishAction(u);return true;
        }
        public bool EndPlayer()
        {
            if(State!=BattleState.Player)return false;
            State=BattleState.Enemy;NextEnemy=0;
            BeginSide(true);
            if(Conquest!=null)PrepareConquestEnemy();
            Report="敌方调度中……";return true;
        }
        public bool StepEnemy()
        {
            if(State!=BattleState.Enemy)return false;
            var foes=Conquest==null?Units.Where(u=>u.enemy).ToArray():Conquest.enemyOrder.Select(id=>Units.Find(u=>u.id==id)).ToArray();
            while(NextEnemy<foes.Length)
            {
                var unit=foes[NextEnemy++];
                if(!Active(unit)||unit.fired)continue;
                EnemyAction(unit);return true;
            }
            EndEnemy();return false;
        }
        public bool Restore(BattleJournal save)
        {
            if(save==null || save.stage!=Stage || save.map!=Order.map || save.round<1 || save.round>Order.limit ||
                save.flags==null || save.flags.Length!=Flags.Length || save.counters==null || save.counters.Length!=Units.Count ||
                save.nextEnemy<0 || save.nextEnemy>Order.foes.Length)return false;
            var occupied=new HashSet<Vector2Int>();
            for(int i=0;i<Units.Count;i++)
            {
                var entry=save.counters[i];var unit=Units[i];
                if(entry==null || entry.id!=unit.id || entry.hp<0 || entry.hp>unit.max || (entry.fired&&!entry.moved))return false;
                var pos=new Vector2Int(entry.x,entry.y);
                if(!Field.TryGetValue(pos,out var terrain)||terrain==Land.Water || (entry.hp>0&&!occupied.Add(pos)))return false;
            }
            if(!Units.Where((u,i)=>!u.enemy&&!u.IsConvoy&&save.counters[i].hp>0).Any() ||
                Units.Where((u,i)=>u.IsConvoy&&save.counters[i].hp==0).Any() ||
                (Order.mode=="hold"?!save.flags[0]:Order.mode!="escort" && save.flags.All(v=>v)))return false;
            for(int i=0;i<Units.Count;i++)
            {
                var e=save.counters[i];var u=Units[i];
                u.cell=new Vector2Int(e.x,e.y);u.hp=e.hp;u.moved=e.moved;u.fired=e.fired;u.shield=Math.Max(0,e.shield);u.mark=Math.Max(0,e.mark);u.slow=Math.Max(0,e.slow);
                u.readyRound=Math.Max(0,e.readyRound);u.slowUntil=e.slowUntil;u.facing=e.facing==0?(u.enemy?-1:1):e.facing;
            }
            if(save.history!=null)foreach(string item in save.history.Where(x=>!string.IsNullOrEmpty(x)).Take(12))history.Add(item);
            Array.Copy(save.flags,Flags,Flags.Length);Round=save.round;NextEnemy=save.nextEnemy;
            State=save.enemyPhase?BattleState.Enemy:BattleState.Player;
            Report="战地记录已恢复，当前为第 "+Round+" 回合。";
            for(int site=0;site<Flags.Length;site++)Flags[site]=DistrictOwner(site);
            Check();
            return true;
        }
        private void EnemyAction(Counter u)
        {
            if(!Active(u)||!u.enemy)return;
            if(Conquest!=null && TryUseMapVehicle(u))return;
            var targets=Units.Where(c=>!c.enemy && c.OnField && !c.EmptyVehicle).ToList();
            var destinations=Reach(u).Keys.Append(u.cell).ToArray();
            var goals=targets.Select(t=>t.cell).ToList();
            if(Conquest!=null)
                goals=ConquestGoals(u,targets);
            else if(u.assignedSite>=0)
            {
                int site=u.assignedSite;
                var inSite=destinations.Where(p=>DistrictAt(p)==site).ToArray();
                if(inSite.Length>0)destinations=inSite;
                else goals=Order.flags[site].Cells.ToList();
                // Take a decisive open hex before spending the action on a shot.
                var strength=DistrictStrength(site);
                if(DistrictAt(u.cell)!=site && Flags[site] && strength.enemy==strength.friendly && inSite.Length>0)
                {
                    Move(u,inSite.OrderBy(p=>Distance(p,u.cell)).First());
                    if(State!=BattleState.Enemy)return;
                }
            }
            else
            {
                var outside=destinations.Where(p=>DistrictAt(p)<0).ToArray();
                if(outside.Length>0)destinations=outside;
            }
            if(TryEnemySkill(u))return;
            var victim=targets.Where(t=>CanFire(u,t)).OrderBy(t=>t.hp).FirstOrDefault();
            if(victim!=null){Fire(u,victim);return;}
            if(goals.Count==0)return;
            var here=u.cell;
            var costs=CostsTo(u,goals);
            var to=destinations.OrderBy(p=>costs.TryGetValue(p,out int v)?v:1000+goals.Min(g=>Distance(p,g))).ThenBy(p=>targets.Count==0?0:targets.Min(t=>Distance(p,t.cell)))
                .ThenBy(p=>Distance(p,here)).ThenBy(p=>p.x).ThenBy(p=>p.y).First();
            if(to!=here && !u.moved)Move(u,to);
            if(Conquest!=null && TryUseMapVehicle(u))return;
            if(TryEnemySkill(u))return;
            victim=targets.Where(t=>CanFire(u,t)).OrderBy(t=>t.hp).FirstOrDefault();
            if(victim!=null)Fire(u,victim);
        }
        public void EndEnemy()
        {
            if(State!=BattleState.Enemy)return;
            if(Conquest!=null && !SettleConquestRound())return;
            if(Conquest==null && Round==Order.limit)
            {
                State=Order.mode=="hold" && Flags[0] ? BattleState.Won : BattleState.Lost;
                Report=State==BattleState.Won ? "换防纵队抵达，山口守备完成。" : "作战时限已到。";return;
            }
            Round++;State=BattleState.Player;
            BeginSide(false);
            Report="第 "+Round+" 回合，轮到我方行动。";
        }
        private void Check()
        {
            if(Conquest!=null){CheckConquestElimination();return;}
            if(!Units.Any(u=>!u.enemy&&!u.IsConvoy&&u.hp>0) || Units.Any(u=>u.IsConvoy&&u.hp==0) || (Order.mode=="hold"&&!Flags[0])){State=BattleState.Lost;Report=Units.Any(u=>u.IsConvoy&&u.hp==0)?"补给车已损失。":Order.mode=="hold"&&!Flags[0]?"守备据点失守。":"出战部队已全部退出战斗。";}
            else if(Order.mode!="hold" && Flags.All(f=>f))
            {
                if(Order.mode=="escort")
                {
                    if(!Units.Any(u=>u.IsConvoy && u.cell==Order.flags[0].Cell))return;
                    Report="补给车已抵达"+Order.flags[0].name+"，接应完成。";Log(Report);
                }
                State=BattleState.Won;
            }
        }
    }
}
