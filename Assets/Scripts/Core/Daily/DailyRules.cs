using System;
using System.Collections.Generic;
using Deepshaft.Economy;
using UnityEngine;

namespace Deepshaft.Daily
{
    /// <summary>What a daily mission counts (SCRUM-16). Stored by name in no save; safe to extend.</summary>
    public enum MissionKind
    {
        /// <summary>Mine collections that brought something in.</summary>
        CollectMine,
        /// <summary>Minion levels bought (a Max tap counts every level).</summary>
        LevelUps,
        /// <summary>Gear levels bought at the Smith (a Max tap counts every level).</summary>
        GearUpgrades,
        /// <summary>Boss fights and Expedition first clears, won or lost.</summary>
        Fights,
        /// <summary>Automated Expedition loot collected (by stopping it or with Collect all).</summary>
        CollectExpedition,
        /// <summary>Summons, new Minion or duplicate.</summary>
        Summons,
    }

    /// <summary>One possible daily mission.</summary>
    [Serializable]
    public class MissionDefinition
    {
        [Tooltip("Stable id stored in saves, e.g. \"collect_mine_3\".")]
        public string id = "";
        [Tooltip("Shown to the player, e.g. \"Collect the Mine 3 times\".")]
        public string text = "";
        public MissionKind kind;
        [Min(1)] public int target = 1;
        public List<ResourceAmount> reward = new List<ResourceAmount>();
        [Tooltip("Only offered once the first Expedition is cleared (it can't be done before that).")]
        public bool afterFirstClear;

        public MissionDefinition() { }

        public MissionDefinition(string id, string text, MissionKind kind, int target, ResourceAmount[] reward, bool afterFirstClear = false)
        {
            this.id = id;
            this.text = text;
            this.kind = kind;
            this.target = target;
            this.reward = new List<ResourceAmount>(reward);
            this.afterFirstClear = afterFirstClear;
        }
    }

    /// <summary>One day of the login calendar.</summary>
    [Serializable]
    public class CalendarDay
    {
        public List<ResourceAmount> reward = new List<ResourceAmount>();

        public CalendarDay() { }
        public CalendarDay(params ResourceAmount[] reward) { this.reward = new List<ResourceAmount>(reward); }
    }

    /// <summary>
    /// The login calendar and daily missions (SCRUM-16, team decisions 2026-12-14), on the GameDatabase asset.
    ///
    /// - Calendar: a 7-day cycle counted in **days played**, not days in a row. Each new local day the next
    ///   gift can be claimed; a missed day costs nothing. After day 7 it starts over.
    /// - Missions: a few small tasks each local day. Unfinished ones are replaced the next day with no loss;
    ///   finished ones that weren't claimed are given automatically.
    /// - Rewards are a first pass (Gold and Iron, Basic Shards, Advanced Shards on day 7); SCRUM-2 tunes them.
    /// </summary>
    [Serializable]
    public class DailyRules
    {
        public List<CalendarDay> calendar = new List<CalendarDay>();
        [Min(0)] public int missionsPerDay = 3;
        public List<MissionDefinition> missions = new List<MissionDefinition>();

        static ResourceAmount R(ResourceId id, long amount) => new ResourceAmount(id, amount);

        public static DailyRules CreateDefault()
        {
            ResourceAmount[] shards = { R(ResourceId.BasicShard, 5) };
            return new DailyRules
            {
                calendar = new List<CalendarDay>
                {
                    new CalendarDay(R(ResourceId.Gold, 300), R(ResourceId.Iron, 100)),
                    new CalendarDay(R(ResourceId.BasicShard, 10)),
                    new CalendarDay(R(ResourceId.Gold, 600), R(ResourceId.Iron, 200)),
                    new CalendarDay(R(ResourceId.BasicShard, 10)),
                    new CalendarDay(R(ResourceId.Gold, 1000), R(ResourceId.Iron, 300)),
                    new CalendarDay(R(ResourceId.BasicShard, 20)),
                    new CalendarDay(R(ResourceId.AdvancedShard, 10)),
                },
                missionsPerDay = 3,
                missions = new List<MissionDefinition>
                {
                    new MissionDefinition("collect_mine_3", "Collect the Mine 3 times", MissionKind.CollectMine, 3, shards),
                    new MissionDefinition("level_up_10", "Buy 10 Minion levels", MissionKind.LevelUps, 10, shards),
                    new MissionDefinition("gear_5", "Buy 5 gear levels at the Smith", MissionKind.GearUpgrades, 5, shards),
                    new MissionDefinition("fight_3", "Fight 3 times (bosses or first clears, win or lose)", MissionKind.Fights, 3, shards),
                    new MissionDefinition("collect_expedition_1", "Collect an automated Expedition's loot", MissionKind.CollectExpedition, 1, shards, afterFirstClear: true),
                    new MissionDefinition("summon_2", "Summon 2 Minions", MissionKind.Summons, 2, shards, afterFirstClear: true),
                },
            };
        }

        public MissionDefinition FindMission(string id)
        {
            if (missions == null || string.IsNullOrEmpty(id)) return null;
            foreach (MissionDefinition m in missions) if (m != null && m.id == id) return m;
            return null;
        }
    }
}
