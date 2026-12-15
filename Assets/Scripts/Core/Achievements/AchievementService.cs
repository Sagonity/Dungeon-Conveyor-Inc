using System;
using System.Collections.Generic;
using Deepshaft.Content;
using Deepshaft.Economy;
using Deepshaft.Expeditions;
using Deepshaft.Minions;
using Deepshaft.State;

namespace Deepshaft.Achievements
{
    /// <summary>An achievement's state right now.</summary>
    public readonly struct AchievementProgress
    {
        public AchievementProgress(AchievementDefinition definition, int current, int target, bool claimed)
        {
            Definition = definition;
            Current = Math.Min(current, target);
            Target = target;
            Claimed = claimed;
        }

        public AchievementDefinition Definition { get; }
        public int Current { get; }
        public int Target { get; }
        public bool Claimed { get; }
        public bool Complete => Current >= Target;
        public bool CanClaim => Complete && !Claimed;
    }

    /// <summary>
    /// One-time milestones (SCRUM-16). Progress is worked out from the save (bosses beaten, Expeditions cleared,
    /// Minions owned, levels, breakthroughs, Smith rank), so nothing extra is counted and an old save gets credit for
    /// what it already did. Only the claims are stored.
    /// </summary>
    public class AchievementService
    {
        readonly GameState state;
        readonly GameDatabase database;

        public AchievementService(GameState state, GameDatabase database)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.database = database ?? throw new ArgumentNullException(nameof(database));
            if (state.achievements == null) state.achievements = new AchievementData();
        }

        List<string> Claimed => state.achievements.claimed;

        /// <summary>Every achievement in content order, with its progress.</summary>
        public List<AchievementProgress> GetAll()
        {
            var all = new List<AchievementProgress>();
            if (database.Achievements.achievements == null) return all;
            foreach (AchievementDefinition a in database.Achievements.achievements)
            {
                if (a == null || string.IsNullOrEmpty(a.id)) continue;
                all.Add(Get(a));
            }
            return all;
        }

        public AchievementProgress Get(AchievementDefinition a)
        {
            int target = a.kind == AchievementKind.AllExpeditionsCleared ? Math.Max(1, CountExpeditions()) : Math.Max(1, a.target);
            return new AchievementProgress(a, Current(a), target, Claimed.Contains(a.id));
        }

        /// <summary>How many are complete but not claimed (for the red dot and the card's header).</summary>
        public int ReadyCount
        {
            get
            {
                int n = 0;
                foreach (AchievementProgress p in GetAll()) if (p.CanClaim) n++;
                return n;
            }
        }

        /// <summary>Gives a complete achievement's reward once. Returns it, or empty if not complete or already claimed.</summary>
        public List<ResourceAmount> Claim(string id, Wallet wallet)
        {
            AchievementDefinition a = database.Achievements.Find(id);
            if (a == null) return new List<ResourceAmount>();
            AchievementProgress p = Get(a);
            if (!p.CanClaim) return new List<ResourceAmount>();
            var reward = new List<ResourceAmount>(a.reward);
            wallet.Add(reward);
            Claimed.Add(a.id);
            return reward;
        }

        int Current(AchievementDefinition a)
        {
            switch (a.kind)
            {
                case AchievementKind.BeatBoss:
                    return state.bosses.defeated.Contains(a.param) ? 1 : 0;
                case AchievementKind.ClearExpedition:
                    return state.expeditions.cleared.Contains(a.param) ? 1 : 0;
                case AchievementKind.OwnRarity:
                    if (!Enum.TryParse(a.param, true, out Rarity wanted)) return 0;
                    foreach (OwnedMinion m in state.minions)
                    {
                        MinionDefinition d = database.FindMinion(m.definitionId);
                        if (d != null && d.Rarity >= wanted) return 1;
                    }
                    return 0;
                case AchievementKind.MinionLevel:
                    int level = 0;
                    foreach (OwnedMinion m in state.minions) level = Math.Max(level, m.level);
                    return level;
                case AchievementKind.MinionBreakthrough:
                    int breakthroughs = 0;
                    foreach (OwnedMinion m in state.minions) breakthroughs = Math.Max(breakthroughs, m.breakthroughs);
                    return breakthroughs;
                case AchievementKind.SmithRank:
                    return state.smith.rank;
                case AchievementKind.AllExpeditionsCleared:
                    int cleared = 0;
                    foreach (ExpeditionDefinition e in database.Expeditions) if (e != null && state.expeditions.cleared.Contains(e.id)) cleared++;
                    return cleared;
                default:
                    return 0;
            }
        }

        int CountExpeditions()
        {
            int n = 0;
            foreach (ExpeditionDefinition e in database.Expeditions) if (e != null) n++;
            return n;
        }
    }
}
