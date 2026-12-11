using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Frontier
{
    public sealed class ConquestZone
    {
        public string name;
        public Vector2Int center;
        public Vector2Int[] cells, spawns;
    }

    public sealed class ConquestFacility
    {
        public string name;
        public VehicleKind kind;
        public int side, zone;
        public Vector2Int pad, entry;
    }

    public sealed class ConquestMap
    {
        [Serializable] private class Cells { public Place[] cells; }
        [Serializable] private class ZoneData : Cells { public string name; public Place center; public Place[] spawns; }
        [Serializable] private class FacilityData { public string name; public VehicleKind kind; public int side, zone; public Place pad, entry; }
        [Serializable] private class Config
        {
            public string id;
            public int width, height, tickets, unitLimit, refillRounds;
            public string battlefield;
            public Cells[] homes, starts;
            public ZoneData[] zones;
            public FacilityData[] facilities;
        }

        private static ConquestMap instance;
        public static ConquestMap Instance => instance ?? (instance = new ConquestMap());
        public readonly string id;
        public readonly string battlefield;
        public readonly int width, height, tickets, unitLimit, refillRounds;
        public readonly Vector2Int[][] starts;
        public readonly Vector2Int[][] homes;
        public readonly ConquestZone[] zones;
        public readonly ConquestFacility[] facilities;
        private readonly int[,] zoneAt, homeAt;
        private readonly Land[,] terrain;

        private ConquestMap()
        {
            var cfg = JsonUtility.FromJson<Config>(Resources.Load<TextAsset>("ConquestRiverbend").text);
            id = cfg.id;
            width = cfg.width;
            height = cfg.height;
            tickets = cfg.tickets;
            unitLimit = cfg.unitLimit;
            refillRounds = cfg.refillRounds;
            battlefield = cfg.battlefield;
            var prefab = Resources.Load<GameObject>("Battlefields/" + battlefield);
            if (!prefab) throw new InvalidOperationException("找不到征服关卡地图 " + battlefield);
            var layers = prefab.GetComponentsInChildren<Tilemap>(true).ToDictionary(t => t.name.ToLowerInvariant());
            terrain = new Land[width,height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var cell = new Vector3Int(x,y,0);
                    if (!layers["ground"].HasTile(cell)) throw new InvalidOperationException("征服关卡缺少地面格 " + cell);
                    terrain[x,y] = Battlefield.ReadTerrain(layers,cell);
                }
            starts = cfg.starts.Select(group => Positions(group.cells)).ToArray();
            homes = cfg.homes.Select(group => Positions(group.cells)).ToArray();
            zones = cfg.zones.Select(z => new ConquestZone {
                name = z.name, center = z.center.Cell, cells = Positions(z.cells), spawns = Positions(z.spawns)
            }).ToArray();
            facilities = cfg.facilities.Select(f => new ConquestFacility {
                name = f.name, side = f.side, kind = f.kind, zone = f.zone, pad = f.pad.Cell, entry = f.entry.Cell
            }).ToArray();
            zoneAt = new int[width,height];
            homeAt = new int[width,height];
            for (int i = 0; i < zones.Length; i++)
                foreach (var p in zones[i].cells) zoneAt[p.x,p.y] = i + 1;
            for (int i = 0; i < cfg.homes.Length; i++)
                foreach (var p in cfg.homes[i].cells) homeAt[p.x,p.y] = i + 1;
        }

        private static Vector2Int[] Positions(Place[] places) => Array.ConvertAll(places, p => p.Cell);
        public bool Inside(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < width && p.y < height;
        public int ZoneAt(Vector2Int p) => Inside(p) ? zoneAt[p.x,p.y] - 1 : -1;
        public int HomeAt(Vector2Int p) => Inside(p) ? homeAt[p.x,p.y] - 1 : -1;
        public bool SpawnCell(int zone, Vector2Int p) => zone >= 0 && zone < zones.Length && Array.IndexOf(zones[zone].spawns,p) >= 0;

        public Land Terrain(Vector2Int p) => terrain[p.x,p.y];

        public Operation Operation()
        {
            Place At(Vector2Int p) => new Place {x=p.x,y=p.y};
            return new Operation {
                title="河湾前线",region="河湾战区",mode="conquest",conquestLayout=this,map=battlefield,width=width,height=height,
                spawns=starts[0].Concat(homes[0]).Distinct().Select(At).ToArray(),
                foes=starts[1].Select((p,i)=>new EnemyDeployment {x=p.x,y=p.y,kind=i}).ToArray(),
                flags=zones.Select(z=>new ObjectiveSite {name=z.name,x=z.center.x,y=z.center.y,
                    approaches=z.cells.Where(p=>p!=z.center).Select(At).ToArray()}).ToArray()
            };
        }

        public static IEnumerable<Vector2Int> Neighbors(Vector2Int p)
        {
            yield return p + Vector2Int.right;
            yield return p + Vector2Int.left;
            int offset = p.y & 1;
            yield return new Vector2Int(p.x + offset, p.y - 1);
            yield return new Vector2Int(p.x + offset - 1, p.y - 1);
            yield return new Vector2Int(p.x + offset, p.y + 1);
            yield return new Vector2Int(p.x + offset - 1, p.y + 1);
        }
    }
}
