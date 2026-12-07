using System;
using System.Collections.Generic;

namespace Frontier
{
    public enum UnitQuery { TerrainCost,AttackPower,Armor,Penetration }
    [Serializable] public sealed class TraitRule { public string op;public int amount; }

    public static class UnitTraits
    {
        private sealed class Modifier
        {
            public UnitQuery query;
            public Func<Counter,Land,int,int,int> apply;
            public Modifier(UnitQuery query,Func<Counter,Land,int,int,int> apply){this.query=query;this.apply=apply;}
        }
        private static readonly Dictionary<string,Modifier> Modifiers=new Dictionary<string,Modifier>{
            {"fieldcraft",new Modifier(UnitQuery.TerrainCost,(u,land,value,n)=>land==Land.Rough?Math.Min(value,n):value)},
            {"plating",new Modifier(UnitQuery.Armor,(u,land,value,n)=>value+n)},
            {"penetration",new Modifier(UnitQuery.Penetration,(u,land,value,n)=>value+n)},
            {"prepared",new Modifier(UnitQuery.AttackPower,(u,land,value,n)=>u.moved?value:value+n)}
        };
        public static bool Supports(string op)=>Modifiers.ContainsKey(op);
        public static int Evaluate(Counter actor,UnitQuery query,int value,Land terrain=Land.Plain)
        {
            foreach(var trait in actor.Type.traits)
            {
                var rule=Modifiers[trait.op];
                if(rule.query==query)value=rule.apply(actor,terrain,value,trait.amount);
            }
            return value;
        }
    }
}
