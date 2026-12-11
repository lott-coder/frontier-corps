using UnityEngine;

namespace Frontier
{
    public sealed partial class Engagement
    {
        private bool CanEnterHome(Counter unit,Vector2Int cell)
        {
            int home=ConquestLayout.HomeAt(cell);
            return home<0 || (unit.facility<0 && home==(unit.enemy?1:0));
        }
        private bool CanEngageLayer(Counter actor,Counter target)
        {
            if(Conquest==null)return true;
            if(ConquestLayout.HomeAt(target.cell)>=0)return false;
            if(actor.Type.aircraft)return actor.airborne && (target.Type.aircraft || target.kind==Tank && !target.EmptyVehicle);
            return !target.airborne;
        }
        public bool CanBoard(Counter infantry,Counter vehicle)
        {
            if(!Active(infantry)||infantry.fired||!infantry.Type.infantry||vehicle==null||!vehicle.OnField||
                !vehicle.EmptyVehicle||!Units.Contains(vehicle))return false;
            if(vehicle.kind==Tank)return Distance(infantry.cell,vehicle.cell)==1;
            var site=ConquestLayout.facilities[vehicle.facility];
            return site.side==ActingSide && vehicle.cell==site.pad && infantry.cell==site.entry;
        }
        public bool Board(Counter infantry,Counter vehicle)
        {
            if(!CanBoard(infantry,vehicle))return false;
            infantry.mountId=vehicle.id;infantry.cell=vehicle.cell;
            vehicle.driverId=infantry.id;vehicle.enemy=infantry.enemy;
            infantry.fired=infantry.moved=vehicle.fired=vehicle.moved=true;
            MapReport(infantry.Name+"接管"+vehicle.Name+"。");FinishAction(vehicle);return true;
        }
        public bool CanExit(Counter vehicle,Vector2Int cell)
        {
            if(!Active(vehicle)||vehicle.driverId<0||vehicle.fired||vehicle.airborne||Distance(vehicle.cell,cell)!=1)return false;
            var driver=Units.Find(u=>u.id==vehicle.driverId);
            return driver!=null && Traversable(driver,cell,out _) && At(cell)==null;
        }
        public Counter ExitVehicle(Counter vehicle,Vector2Int cell)
        {
            if(!CanExit(vehicle,cell))return null;
            var driver=Units.Find(u=>u.id==vehicle.driverId);
            driver.cell=cell;driver.mountId=-1;vehicle.driverId=-1;
            var site=ConquestLayout.facilities[vehicle.facility];
            vehicle.enemy=(site.zone<0?site.side:SiteOwner(site.zone))==1;
            driver.fired=driver.moved=vehicle.fired=vehicle.moved=true;
            MapReport(driver.Name+"离开"+vehicle.Name+"。");FinishAction(driver);return driver;
        }
        public bool CanFly(Counter plane)
        {
            if(!Active(plane)||!plane.Type.aircraft||plane.fired)return false;
            var airport=ConquestLayout.facilities[plane.facility];
            return airport.side==ActingSide && plane.cell==airport.pad &&
                (plane.airborne?At(plane.cell)==null:!plane.moved && At(plane.cell,true)==null);
        }
        public bool ToggleFlight(Counter plane)
        {
            if(!CanFly(plane))return false;
            plane.airborne=!plane.airborne;
            if(!plane.airborne)plane.fired=plane.moved=true;
            MapReport(plane.airborne?"战机起飞。":"战机已降落。");return true;
        }
        private void DestroyMapVehicle(Counter v)
        {
            if(v.driverId>=0)
            {
                var driver=Units.Find(t=>t.id==v.driverId);driver.hp=0;driver.mountId=-1;
                v.driverId=-1;
            }
            v.airborne=false;Conquest.facilityTimers[v.facility]=ConquestLayout.refillRounds;
        }
    }
}
