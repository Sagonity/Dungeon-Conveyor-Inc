using System;
using System.Collections.Generic;
using Deepshaft.Achievements;
using Deepshaft.Bosses;
using Deepshaft.Daily;
using Deepshaft.Economy;
using Deepshaft.Expeditions;
using Deepshaft.Minions;
using Deepshaft.Mining;
using Deepshaft.Roster;
using Deepshaft.Session;
using Deepshaft.Smith;
using Deepshaft.Time;

namespace Deepshaft.State
{
    /// <summary>
    /// Everything that is saved: the whole player progress as plain data.
    /// Systems (Mining, Expeditions, ...) read and change it; <see cref="Save.SaveService"/>
    /// writes it to disk as JSON.
    ///
    /// Rules for changing this class:
    /// - Only [Serializable] types, Lists and primitives (JsonUtility: no dictionaries, no DateTime).
    /// - Times are Unix milliseconds in UTC (<see cref="UnixTime"/>).
    /// - Adding a field is safe: old saves load with the default value.
    /// - Renaming or changing the meaning of a field needs a version bump and a migration
    ///   in <see cref="Save.SaveMigrations"/>.
    /// </summary>
    [Serializable]
    public class GameState
    {
        /// <summary>Save format version. Bump it when a migration is needed.</summary>
        public const int CurrentVersion = 2;

        /// <summary>
        /// 0 means "not a save" (e.g. empty JSON). Set by <see cref="CreateNew"/> and on every save.
        /// </summary>
        public int version;
        public long createdAtUnixMs;
        public long lastSavedAtUnixMs;

        public WalletData wallet = new WalletData();

        public List<OwnedMinion> minions = new List<OwnedMinion>();
        public int nextMinionInstanceId = 1;

        /// <summary>
        /// Highest tier the player can play (1 at start). Raised by
        /// <see cref="Progression.TierProgressionService"/> when the next tier's requirements are met.
        /// </summary>
        public int highestUnlockedTier = 1;

        /// <summary>Automatic mining progress. Read and changed through <see cref="MiningService"/>.</summary>
        public MiningData mining = new MiningData();

        /// <summary>Who works in the Mine and who is in the Adventure team. Changed through <see cref="RosterService"/>.</summary>
        public RosterData roster = new RosterData();

        /// <summary>Which Mine Tier Bosses are beaten. Changed through <see cref="BossService"/>.</summary>
        public BossData bosses = new BossData();

        /// <summary>Expedition first clears and the running automated Expedition. Changed through <see cref="ExpeditionService"/>.</summary>
        public ExpeditionData expeditions = new ExpeditionData();

        /// <summary>Smith ranks learned with boss materials. Changed through <see cref="SmithService"/>.</summary>
        public SmithData smith = new SmithData();

        /// <summary>Local playtest event log (SCRUM-8). Written through <see cref="PlaytestLog"/>.</summary>
        public PlaytestLogData playtest = new PlaytestLogData();

        /// <summary>Login calendar and daily missions (SCRUM-16). Changed through <see cref="DailyService"/>.</summary>
        public DailyData daily = new DailyData();

        /// <summary>Achievements claimed (SCRUM-16). Changed through <see cref="AchievementService"/>.</summary>
        public AchievementData achievements = new AchievementData();

        public static GameState CreateNew(IClock clock)
        {
            long now = UnixTime.ToUnixMs(clock.UtcNow);
            return new GameState
            {
                version = CurrentVersion,
                createdAtUnixMs = now,
                lastSavedAtUnixMs = now,
                mining = new MiningData { lastBankedAtUnixMs = now },
            };
        }

        /// <summary>Adds a new level-1 Minion and returns it.</summary>
        public OwnedMinion AddMinion(string definitionId)
        {
            if (string.IsNullOrEmpty(definitionId)) throw new ArgumentException("Definition id is required.", nameof(definitionId));
            var minion = new OwnedMinion
            {
                instanceId = nextMinionInstanceId++,
                definitionId = definitionId,
                level = 1,
                breakthroughs = 0,
            };
            minions.Add(minion);
            return minion;
        }

        public OwnedMinion FindMinion(int instanceId)
        {
            foreach (OwnedMinion m in minions)
            {
                if (m.instanceId == instanceId) return m;
            }
            return null;
        }

        /// <summary>
        /// Fixes up data that JsonUtility may leave null (e.g. fields missing from older saves).
        /// Called after loading.
        /// </summary>
        public void EnsureValid()
        {
            if (wallet == null) wallet = new WalletData();
            if (wallet.balances == null) wallet.balances = new List<ResourceAmount>();
            if (minions == null) minions = new List<OwnedMinion>();
            if (highestUnlockedTier < 1) highestUnlockedTier = 1;
            if (mining == null) mining = new MiningData();
            if (mining.pending == null) mining.pending = new List<MinedAmount>();
            if (roster == null) roster = new RosterData();
            if (roster.miners == null) roster.miners = new List<int>();
            if (roster.adventureTeam == null) roster.adventureTeam = new List<int>();
            if (bosses == null) bosses = new BossData();
            if (bosses.defeated == null) bosses.defeated = new List<string>();
            if (expeditions == null) expeditions = new ExpeditionData();
            if (expeditions.cleared == null) expeditions.cleared = new List<string>();
            if (expeditions.activeId == null) expeditions.activeId = "";
            if (expeditions.pending == null) expeditions.pending = new List<MinedAmount>();
            if (smith == null) smith = new SmithData();
            if (smith.rank < 0) smith.rank = 0;
            if (playtest == null) playtest = new PlaytestLogData();
            if (playtest.events == null) playtest.events = new List<PlaytestEvent>();
            playtest.events.RemoveAll(e => e == null);

            int maxId = 0;
            foreach (OwnedMinion m in minions)
            {
                if (m.level < 1) m.level = 1;
                if (m.breakthroughs < 0) m.breakthroughs = 0;
                if (m.equipment == null) m.equipment = new List<Equipment.OwnedEquipment>();
                m.equipment.RemoveAll(e => e == null);
                foreach (Equipment.OwnedEquipment e in m.equipment)
                {
                    if (e.level < 1) e.level = 1;
                    if (e.breakthroughs < 0) e.breakthroughs = 0;
                }
                if (m.instanceId > maxId) maxId = m.instanceId;
            }
            if (nextMinionInstanceId <= maxId) nextMinionInstanceId = maxId + 1;
        }
    }
}
