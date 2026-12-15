using System;
using System.Linq;
using Deepshaft.Achievements;
using Deepshaft.Content;
using Deepshaft.Economy;
using Deepshaft.Minions;
using Deepshaft.Roster;
using Deepshaft.Save;
using Deepshaft.Session;
using Deepshaft.State;
using Deepshaft.Time;
using NUnit.Framework;
using UnityEngine;

namespace Deepshaft.Tests
{
    /// <summary>
    /// Achievements (SCRUM-16): progress comes from the save, each can be claimed once, and an old save gets
    /// credit for what it already did.
    /// </summary>
    public class AchievementTests
    {
        MemorySaveStorage storage;
        ManualClock clock;
        MinionDefinition miner, tank, fighter, support, epicMage;
        GameDatabase database;

        [SetUp]
        public void SetUp()
        {
            storage = new MemorySaveStorage();
            clock = new ManualClock(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
            miner = Make("miner", MinionKind.Miner, MinionRole.None, Rarity.Common);
            tank = Make("tank", MinionKind.Adventure, MinionRole.Tank, Rarity.Common);
            fighter = Make("fighter", MinionKind.Adventure, MinionRole.Fighter, Rarity.Common);
            support = Make("support", MinionKind.Adventure, MinionRole.Support, Rarity.Common);
            epicMage = Make("mage_e", MinionKind.Adventure, MinionRole.Mage, Rarity.Epic);
            database = ScriptableObject.CreateInstance<GameDatabase>();
            database.EditorSetMinions(new[] { miner, tank, fighter, support, epicMage });
            database.EditorSetRoster(new RosterRules { minerSlots = 3, adventureSlots = 3 });
            database.EditorSetStarterMinions(new[] { "miner", "tank", "fighter", "support" });
            database.EditorSetNewGameResources(new ResourceAmount[0]);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (MinionDefinition d in new[] { miner, tank, fighter, support, epicMage }) UnityEngine.Object.DestroyImmediate(d);
            UnityEngine.Object.DestroyImmediate(database);
        }

        static MinionDefinition Make(string id, MinionKind kind, MinionRole role, Rarity rarity)
        {
            var d = ScriptableObject.CreateInstance<MinionDefinition>();
            d.EditorSetup(id, kind, role, rarity);
            return d;
        }

        GameSession NewSession() => new GameSession(database, storage, clock, 1);

        static AchievementProgress P(GameSession g, string id) => g.Achievements.GetAll().First(p => p.Definition.id == id);

        [Test]
        public void NewGame_NothingToClaim()
        {
            GameSession game = NewSession();
            Assert.AreEqual(0, game.Achievements.ReadyCount);
            Assert.AreEqual(1, P(game, "level_10").Current, "Progress shows the highest level so far.");
            Assert.AreEqual(10, P(game, "level_10").Target);
        }

        [Test]
        public void BeatingTheBoss_CompletesIt_AndItCanBeClaimedOnce()
        {
            GameSession game = NewSession();
            game.Wallet.Add(ResourceId.Gold, 1000000);
            game.Wallet.Add(ResourceId.Iron, 1000000);
            foreach (OwnedMinion m in game.Roster.GetTeam()) game.LevelUpMinionMax(m.instanceId);
            Assume.That(game.FightBoss(DefaultAdventureContent.Tier1Boss).Won);

            Assert.IsTrue(P(game, "beat_tier1").CanClaim);
            long shards = game.Wallet.Get(ResourceId.BasicShard);
            Assert.AreEqual(10, game.ClaimAchievement("beat_tier1").Sum(r => r.amount));
            Assert.AreEqual(shards + 10, game.Wallet.Get(ResourceId.BasicShard));
            Assert.IsEmpty(game.ClaimAchievement("beat_tier1"), "Only once.");
            Assert.IsTrue(NewSession().Achievements.GetAll().First(p => p.Definition.id == "beat_tier1").Claimed, "Saved.");
        }

        [Test]
        public void NotComplete_CantBeClaimed()
        {
            GameSession game = NewSession();
            Assert.IsEmpty(game.ClaimAchievement("beat_tier3"));
            Assert.AreEqual(0, game.Wallet.Get(ResourceId.AdvancedShard));
        }

        [Test]
        public void OwnRarity_CountsThatRarityOrBetter()
        {
            GameSession game = NewSession();
            Assert.IsFalse(P(game, "own_rare").Complete);
            game.Roster.AddMinion("mage_e");

            Assert.IsTrue(P(game, "own_rare").Complete, "An Epic counts for Rare or better.");
            Assert.IsTrue(P(game, "own_epic").Complete);
            Assert.IsFalse(P(game, "own_legendary").Complete);
        }

        [Test]
        public void AllExpeditions_TargetIsTheNumberOfExpeditions()
        {
            GameSession game = NewSession();
            AchievementProgress p = P(game, "clear_all");
            Assert.AreEqual(database.Expeditions.Count, p.Target);
            game.State.expeditions.cleared.Add(DefaultAdventureContent.Tier1Expedition);
            Assert.AreEqual(1, P(game, "clear_all").Current);
        }

        [Test]
        public void AnOldSave_GetsCreditForWhatItAlreadyDid()
        {
            GameSession game = NewSession();
            game.State.bosses.defeated.Add(DefaultAdventureContent.Tier1Boss);
            game.State.smith.rank = 1;
            game.Save();

            GameSession reloaded = NewSession();
            Assert.IsTrue(P(reloaded, "beat_tier1").CanClaim);
            Assert.IsTrue(P(reloaded, "smith_1").CanClaim);
            Assert.AreEqual(2, reloaded.Achievements.ReadyCount);
        }

        [Test]
        public void EveryDefaultAchievement_HasAUniqueId_AndAReward()
        {
            AchievementRules rules = AchievementRules.CreateDefault();
            Assert.AreEqual(rules.achievements.Count, rules.achievements.Select(a => a.id).Distinct().Count());
            Assert.IsTrue(rules.achievements.All(a => a.reward.Count > 0 && !string.IsNullOrEmpty(a.text)));
        }
    }
}
