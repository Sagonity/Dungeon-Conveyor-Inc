using System;
using System.Collections.Generic;
using Deepshaft.Content;
using Deepshaft.Economy;
using UnityEngine;

namespace Deepshaft.Achievements
{
    /// <summary>What an achievement measures (SCRUM-16). Read from the save, so old saves get credit too.</summary>
    public enum AchievementKind
    {
        /// <summary>Beat the boss whose id is in <see cref="AchievementDefinition.param"/>.</summary>
        BeatBoss,
        /// <summary>First-clear the Expedition whose id is in <see cref="AchievementDefinition.param"/>.</summary>
        ClearExpedition,
        /// <summary>Own a Minion of the rarity in <see cref="AchievementDefinition.param"/> or better.</summary>
        OwnRarity,
        /// <summary>Any Minion reaches level <see cref="AchievementDefinition.target"/>.</summary>
        MinionLevel,
        /// <summary>Any Minion has <see cref="AchievementDefinition.target"/> breakthroughs.</summary>
        MinionBreakthrough,
        /// <summary>The Smith reaches rank <see cref="AchievementDefinition.target"/>.</summary>
        SmithRank,
        /// <summary>Every Expedition in the content is cleared (the target is the number of Expeditions).</summary>
        AllExpeditionsCleared,
    }

    [Serializable]
    public class AchievementDefinition
    {
        [Tooltip("Stable id stored in saves, e.g. \"beat_tier1\". Never change it after release.")]
        public string id = "";
        [Tooltip("Shown to the player, e.g. \"Beat the Tier 1 boss\".")]
        public string text = "";
        public AchievementKind kind;
        [Tooltip("Boss id, Expedition id or rarity name, depending on the kind.")]
        public string param = "";
        [Min(1)] public int target = 1;
        public List<ResourceAmount> reward = new List<ResourceAmount>();

        public AchievementDefinition() { }

        public AchievementDefinition(string id, string text, AchievementKind kind, int target, string param, params ResourceAmount[] reward)
        {
            this.id = id;
            this.text = text;
            this.kind = kind;
            this.target = target;
            this.param = param ?? "";
            this.reward = new List<ResourceAmount>(reward);
        }
    }

    /// <summary>
    /// One-time milestones with a reward (SCRUM-16, team decision 2026-12-15). They reward real progress, not
    /// grinding: bosses, first clears, rarer Minions, levels, breakthroughs, the Smith and finishing the prototype.
    /// Rewards are a first pass; SCRUM-2 tunes them.
    /// </summary>
    [Serializable]
    public class AchievementRules
    {
        public List<AchievementDefinition> achievements = new List<AchievementDefinition>();

        static ResourceAmount R(ResourceId id, long amount) => new ResourceAmount(id, amount);

        public static AchievementRules CreateDefault() => new AchievementRules
        {
            achievements = new List<AchievementDefinition>
            {
                new AchievementDefinition("beat_tier1", "Beat the Tier 1 boss", AchievementKind.BeatBoss, 1, DefaultAdventureContent.Tier1Boss, R(ResourceId.BasicShard, 10)),
                new AchievementDefinition("clear_tier1", "Clear the Tier 1 Expedition", AchievementKind.ClearExpedition, 1, DefaultAdventureContent.Tier1Expedition, R(ResourceId.BasicShard, 10)),
                new AchievementDefinition("beat_tier2", "Beat the Tier 2 boss", AchievementKind.BeatBoss, 1, DefaultAdventureContent.Tier2Boss, R(ResourceId.BasicShard, 20)),
                new AchievementDefinition("clear_tier2", "Clear the Tier 2 Expedition", AchievementKind.ClearExpedition, 1, DefaultAdventureContent.Tier2Expedition, R(ResourceId.BasicShard, 20)),
                new AchievementDefinition("beat_tier3", "Beat the Tier 3 boss", AchievementKind.BeatBoss, 1, DefaultAdventureContent.Tier3Boss, R(ResourceId.AdvancedShard, 10)),
                new AchievementDefinition("clear_all", "Clear every Expedition", AchievementKind.AllExpeditionsCleared, 1, "", R(ResourceId.AdvancedShard, 20)),
                new AchievementDefinition("own_rare", "Get a Rare Minion (or better)", AchievementKind.OwnRarity, 1, "Rare", R(ResourceId.BasicShard, 10)),
                new AchievementDefinition("own_epic", "Get an Epic Minion (or better)", AchievementKind.OwnRarity, 1, "Epic", R(ResourceId.AdvancedShard, 5)),
                new AchievementDefinition("own_legendary", "Get a Legendary Minion", AchievementKind.OwnRarity, 1, "Legendary", R(ResourceId.AdvancedShard, 10)),
                new AchievementDefinition("level_10", "Raise a Minion to level 10", AchievementKind.MinionLevel, 10, "", R(ResourceId.Gold, 500), R(ResourceId.Iron, 200)),
                new AchievementDefinition("level_20", "Raise a Minion to level 20", AchievementKind.MinionLevel, 20, "", R(ResourceId.Gold, 1500), R(ResourceId.Iron, 500)),
                new AchievementDefinition("level_30", "Raise a Minion to level 30", AchievementKind.MinionLevel, 30, "", R(ResourceId.Gold, 4000), R(ResourceId.Iron, 1500)),
                new AchievementDefinition("breakthrough_1", "Break through a Minion", AchievementKind.MinionBreakthrough, 1, "", R(ResourceId.BasicShard, 10)),
                new AchievementDefinition("smith_1", "Teach the Smith a rank", AchievementKind.SmithRank, 1, "", R(ResourceId.Gold, 500)),
                new AchievementDefinition("smith_3", "Teach the Smith every rank", AchievementKind.SmithRank, 3, "", R(ResourceId.AdvancedShard, 10)),
            },
        };

        public AchievementDefinition Find(string id)
        {
            if (achievements == null || string.IsNullOrEmpty(id)) return null;
            foreach (AchievementDefinition a in achievements) if (a != null && a.id == id) return a;
            return null;
        }
    }
}
