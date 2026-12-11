using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    public sealed partial class Engagement
    {
        private void PrepareConquestEnemy()
        {
            if(Conquest.tickets[1]>2 || ArmySize(1)<3)
            {
                var airport=ConquestLayout.facilities.First(f=>f.side==1 && f.kind==VehicleKind.Fighter);
                var plane=At(airport.pad);
                var spawns=ConquestLayout.zones.SelectMany(z=>z.spawns).Concat(ConquestLayout.homes[1]);
                if(plane!=null && plane.EmptyVehicle && !Units.Any(u=>u.enemy && u.OnField && u.Type.infantry))
                    spawns=ConquestLayout.homes[1].OrderBy(p=>Distance(p,airport.entry)).Concat(spawns);
                else spawns=spawns.OrderBy(p=>Distance(p,ConquestLayout.zones[1].center));
                foreach(var p in spawns)
                    if(DeployInfantry(Round%2==1?ScoutInfantry:LineInfantry,p)!=null)break;
            }
            Conquest.enemyOrder=Units.Where(u=>u.enemy&&u.OnField&&!u.EmptyVehicle).Select(u=>u.id).ToArray();
        }
        private bool TryUseMapVehicle(Counter unit)
        {
            if(unit.Type.aircraft)
            {
                if(!unit.airborne)ToggleFlight(unit);
                return !unit.airborne;
            }
            if(!unit.Type.infantry || unit.fired)return false;
            var vehicle=Units.FirstOrDefault(v=>CanBoard(unit,v));
            if(vehicle!=null)return Board(unit,vehicle);
            if(unit.moved || ConquestLayout.HomeAt(unit.cell)!=1)return false;
            var airport=ConquestLayout.facilities.First(f=>f.side==1 && f.kind==VehicleKind.Fighter);
            var plane=At(airport.pad);
            if(plane==null || !plane.EmptyVehicle || !Move(unit,airport.entry))return false;
            return Board(unit,plane);
        }
        private List<Vector2Int> ConquestGoals(Counter unit,List<Counter> opponents)
        {
            if(unit.airborne)
            {
                var prey=opponents.Where(t=>CanEngageLayer(unit,t)).Select(t=>t.cell).ToList();
                if(prey.Count>0)return prey;
            }
            int site=Enumerable.Range(0,Flags.Length).OrderByDescending(i=>{
                var garrison=DistrictStrength(i);
                int score=SiteOwner(i)!=1?25:garrison.friendly>0?15:0;
                return score-3*garrison.enemy-Distance(unit.cell,Order.flags[i].Cell);
            }).First();
            return Order.flags[site].Cells.ToList();
        }
    }
}
