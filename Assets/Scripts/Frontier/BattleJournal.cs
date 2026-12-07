using System;
using System.Linq;
using UnityEngine;

namespace Frontier
{
    [Serializable] public sealed class CounterEntry
    {
        public int id,hp,x,y,shield,mark,slow,slowUntil,readyRound,facing;
        public bool moved,fired;
    }

    [Serializable] public sealed class BattleJournal
    {
        public string map;
        public int stage,round,nextEnemy;
        public bool enemyPhase;
        public bool[] flags;
        public CounterEntry[] counters;
        public string[] history;

        public static BattleJournal Capture(Engagement battle)
        {
            return new BattleJournal {
                map=battle.Order.map,stage=battle.Stage,round=battle.Round,
                enemyPhase=battle.State==BattleState.Enemy,nextEnemy=battle.NextEnemy,flags=(bool[])battle.Flags.Clone(),
                history=battle.History.ToArray(),
                counters=battle.Units.Select(u=>new CounterEntry {id=u.id,hp=u.hp,x=u.cell.x,y=u.cell.y,moved=u.moved,fired=u.fired,shield=u.shield,mark=u.mark,slow=u.slow,slowUntil=u.slowUntil,readyRound=u.readyRound,facing=u.facing}).ToArray()
            };
        }
    }

    [Serializable] public sealed class ServiceRecord
    {
        public int stars,bestRound;
    }
}
