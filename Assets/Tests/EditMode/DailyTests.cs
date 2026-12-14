using System;
using System.Collections.Generic;
using System.Linq;
using Deepshaft.Content;
using Deepshaft.Daily;
using Deepshaft.Economy;
using Deepshaft.Minions;
using Deepshaft.Roster;
using Deepshaft.Save;
using Deepshaft.Session;
using Deepshaft.Time;
using NUnit.Framework;
using UnityEngine;

namespace Deepshaft.Tests
{
    /// <summary>
    /// Login calendar and daily missions (SCRUM-16): days played (not in a row), local midnight, a clock set
    /// backwards gives nothing new, unfinished missions just refresh, finished ones are never lost.
    /// Local time is UTC+1 in these tests (Norway in winter), so 23:30 UTC is already the next day.
    /// </summary>
    public class DailyTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
        static DateTime ToLocal(DateTime utc) => utc.AddHours(1);

        ManualClock clock;
        MemorySaveStorage storage;
        MinionDefinition miner, tank, fighter, support;
        GameDatabase database;

        [SetUp]
        public void SetUp()
        {
            clock = new ManualClock(Start);
            storage = new MemorySaveStorage();
            miner = Make("miner", MinionKind.Miner, MinionRole.None);
            tank = Make("tank", MinionKind.Adventure, MinionRole.Tank);
            fighter = Make("fighter", MinionKind.Adventure, MinionRole.Fighter);
            support = Make("support", MinionKind.Adventure, MinionRole.Support);
            database = ScriptableObject.CreateInstance<GameDatabase>();
            database.EditorSetMinions(new[] { miner, tank, fighter, support });
            database.EditorSetRoster(new RosterRules { minerSlots = 3, adventureSlots = 3 });
            database.EditorSetStarterMinions(new[] { "miner", "tank", "fighter", "support" });
            database.EditorSetNewGameResources(new ResourceAmount[0]);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (MinionDefinition d in new[] { miner, tank, fighter, support }) UnityEngine.Object.DestroyImmediate(d);
            UnityEngine.Object.DestroyImmediate(database);
        }

        static MinionDefinition Make(string id, MinionKind kind, MinionRole role)
        {
            var d = ScriptableObject.CreateInstance<MinionDefinition>();
            d.EditorSetup(id, kind, role, Rarity.Common);
            return d;
        }

        GameSession NewSession() => new GameSession(database, storage, clock, 1, ToLocal);

        static long Get(GameSession g, ResourceId id) => g.Wallet.Get(id);

        // ---------- Login calendar ----------

        [Test]
        public void Calendar_OneGiftPerLocalDay_InOrder()
        {
            GameSession game = NewSession();
            Assert.IsTrue(game.Daily.CanClaimCalendar);
            Assert.AreEqual(1, game.Daily.NextCalendarDay);

            List<ResourceAmount> day1 = game.ClaimDailyGift();
            CollectionAssert.AreEqual(database.Daily.calendar[0].reward, day1);
            Assert.AreEqual(300, Get(game, ResourceId.Gold));
            Assert.IsFalse(game.Daily.CanClaimCalendar, "Once per day.");
            Assert.IsEmpty(game.ClaimDailyGift());

            clock.Set(new DateTime(2026, 12, 14, 22, 59, 0, DateTimeKind.Utc)); // 23:59 local
            Assert.IsFalse(game.Daily.CanClaimCalendar);
            clock.Set(new DateTime(2026, 12, 14, 23, 0, 0, DateTimeKind.Utc));  // 00:00 local, the next day
            Assert.IsTrue(game.Daily.CanClaimCalendar);
            Assert.AreEqual(2, game.Daily.NextCalendarDay);
            game.ClaimDailyGift();
            Assert.AreEqual(10, Get(game, ResourceId.BasicShard));
        }

        [Test]
        public void Calendar_CountsDaysPlayed_NotDaysInARow()
        {
            GameSession game = NewSession();
            game.ClaimDailyGift();
            clock.Advance(TimeSpan.FromDays(9)); // away for 9 days

            Assert.AreEqual(2, game.Daily.NextCalendarDay, "A missed day costs nothing: the next gift just waits.");
            game.ClaimDailyGift();
            Assert.AreEqual(3, game.Daily.NextCalendarDay);
        }

        [Test]
        public void Calendar_StartsOverAfterDay7_WithTheBigGiftOnDay7()
        {
            GameSession game = NewSession();
            for (int day = 1; day <= 7; day++)
            {
                game.ClaimDailyGift();
                clock.Advance(TimeSpan.FromDays(1));
            }
            Assert.AreEqual(10, Get(game, ResourceId.AdvancedShard), "Day 7: Advanced Shards.");
            Assert.AreEqual(1, game.Daily.NextCalendarDay);
            Assert.AreEqual(0, game.Daily.ClaimedInCycle);
        }

        [Test]
        public void Calendar_ClockSetBackwards_GivesNothingNew()
        {
            GameSession game = NewSession();
            game.ClaimDailyGift();
            clock.Set(Start.AddDays(-3));

            Assert.IsFalse(game.Daily.CanClaimCalendar);
            Assert.IsEmpty(game.ClaimDailyGift());
        }

        [Test]
        public void Calendar_IsSaved()
        {
            NewSession().ClaimDailyGift();
            GameSession reloaded = NewSession();

            Assert.IsFalse(reloaded.Daily.CanClaimCalendar);
            Assert.AreEqual(2, reloaded.Daily.NextCalendarDay);
        }

        // ---------- Missions ----------

        [Test]
        public void Missions_ThreeAday_OnlyOnesThePlayerCanDo()
        {
            GameSession game = NewSession();

            Assert.AreEqual(3, game.Daily.Missions.Count);
            foreach (MissionProgress m in game.Daily.Missions)
            {
                Assert.IsFalse(game.Daily.Definition(m).afterFirstClear, m.id + " needs a cleared Expedition, which a new game doesn't have.");
            }
        }

        [Test]
        public void Missions_SameDay_SameSet_NewDay_NewSet()
        {
            GameSession game = NewSession();
            string[] today = game.Daily.Missions.Select(m => m.id).ToArray();
            Assert.AreEqual(today, NewSession().Daily.Missions.Select(m => m.id).ToArray(), "Reloading doesn't reroll.");

            clock.Advance(TimeSpan.FromDays(1));
            GameSession tomorrow = NewSession();
            Assert.AreEqual(Start.AddDays(1).AddHours(1).ToString("yyyy-MM-dd"), tomorrow.State.daily.missionsDay);
        }

        [Test]
        public void Mission_CountsActions_AndCanBeClaimedOnce()
        {
            DailyRules rules = DailyRules.CreateDefault();
            rules.missions = new List<MissionDefinition>
            {
                new MissionDefinition("fight_2", "Fight 2 times", MissionKind.Fights, 2, new[] { new ResourceAmount(ResourceId.BasicShard, 5) }),
            };
            database.EditorSetDaily(rules);
            GameSession game = NewSession();

            Assert.IsEmpty(game.ClaimMission("fight_2"), "Not finished yet.");
            game.FightBoss(DefaultAdventureContent.Tier1Boss);
            Assert.AreEqual(1, game.Daily.Missions[0].progress);
            game.FightBoss(DefaultAdventureContent.Tier1Boss);
            game.FightBoss(DefaultAdventureContent.Tier1Boss);
            Assert.AreEqual(2, game.Daily.Missions[0].progress, "Stops at the target.");
            Assert.IsTrue(game.Daily.AnythingToClaim || game.Daily.CanClaimCalendar);

            long before = Get(game, ResourceId.BasicShard); // the boss's first win gave shards too
            Assert.AreEqual(5, game.ClaimMission("fight_2").Sum(r => r.amount));
            Assert.IsEmpty(game.ClaimMission("fight_2"), "Only once.");
            Assert.AreEqual(before + 5, Get(game, ResourceId.BasicShard));
        }

        [Test]
        public void Mission_MaxCountsEveryLevel()
        {
            DailyRules rules = DailyRules.CreateDefault();
            rules.missions = new List<MissionDefinition>
            {
                new MissionDefinition("level_up_10", "Buy 10 levels", MissionKind.LevelUps, 10, new[] { new ResourceAmount(ResourceId.BasicShard, 5) }),
            };
            database.EditorSetDaily(rules);
            GameSession game = NewSession();
            game.Wallet.Add(ResourceId.Gold, 1000000);
            game.Wallet.Add(ResourceId.Iron, 1000000);

            game.LevelUpMinionMax(game.Roster.GetTeam()[0].instanceId);

            Assert.AreEqual(10, game.Daily.Missions[0].progress);
        }

        [Test]
        public void FinishedButUnclaimedMissions_AreGivenTheNextDay_UnfinishedOnesJustRefresh()
        {
            DailyRules rules = DailyRules.CreateDefault();
            rules.missions = new List<MissionDefinition>
            {
                new MissionDefinition("fight_1", "Fight once", MissionKind.Fights, 1, new[] { new ResourceAmount(ResourceId.BasicShard, 5) }),
                new MissionDefinition("fight_99", "Fight 99 times", MissionKind.Fights, 99, new[] { new ResourceAmount(ResourceId.AdvancedShard, 50) }),
            };
            database.EditorSetDaily(rules);
            GameSession game = NewSession();
            game.FightBoss(DefaultAdventureContent.Tier1Boss);
            long basic = Get(game, ResourceId.BasicShard), advanced = Get(game, ResourceId.AdvancedShard);

            clock.Advance(TimeSpan.FromDays(1));
            GameSession nextDay = NewSession();

            CollectionAssert.AreEqual(new[] { "fight_1" }, nextDay.StartRefresh.AutoClaimed, "The finished one is given, not lost.");
            Assert.AreEqual(basic + 5, Get(nextDay, ResourceId.BasicShard));
            Assert.AreEqual(advanced, Get(nextDay, ResourceId.AdvancedShard), "The unfinished one gives nothing and nothing is taken.");
            Assert.IsTrue(nextDay.Daily.Missions.All(m => m.progress == 0 && !m.claimed), "Today's set starts fresh.");
        }

        [Test]
        public void Refresh_DuringASession_WhenMidnightPasses()
        {
            GameSession game = NewSession();
            string before = game.State.daily.missionsDay;
            clock.Advance(TimeSpan.FromDays(1));

            Assert.IsTrue(game.RefreshDaily().Refreshed);
            Assert.AreNotEqual(before, game.State.daily.missionsDay);
            Assert.IsFalse(game.RefreshDaily().Refreshed, "Only once per day.");
        }
    }
}
