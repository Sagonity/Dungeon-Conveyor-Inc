using System;
using System.Collections.Generic;
using System.Globalization;
using Deepshaft.Content;
using Deepshaft.Economy;
using Deepshaft.State;
using Deepshaft.Time;

namespace Deepshaft.Daily
{
    /// <summary>What a mission refresh did: missions from an earlier day given automatically, and the new set.</summary>
    public sealed class DailyRefresh
    {
        public static readonly DailyRefresh None = new DailyRefresh(false, new List<string>(), new List<ResourceAmount>(), new List<string>());

        public DailyRefresh(bool refreshed, List<string> autoClaimed, List<ResourceAmount> autoReward, List<string> newMissions)
        {
            Refreshed = refreshed;
            AutoClaimed = autoClaimed;
            AutoReward = autoReward;
            NewMissions = newMissions;
        }

        /// <summary>True when a new day's missions were set up.</summary>
        public bool Refreshed { get; }

        /// <summary>Finished but unclaimed missions from the earlier day, given automatically (never lost).</summary>
        public IReadOnlyList<string> AutoClaimed { get; }
        public IReadOnlyList<ResourceAmount> AutoReward { get; }
        public IReadOnlyList<string> NewMissions { get; }
    }

    /// <summary>
    /// Login calendar and daily missions (SCRUM-16). A "day" is the player's local calendar day; the date of
    /// the last claim and of the current missions is saved, and a clock set backwards to an earlier date
    /// counts as the same day (nothing new to claim). Later the day should come from the server clock
    /// (SCRUM-17) so it can't be farmed by changing the device clock.
    /// </summary>
    public class DailyService
    {
        readonly GameState state;
        readonly GameDatabase database;
        readonly IClock clock;
        readonly Func<DateTime, DateTime> toLocal;

        /// <param name="toLocal">UTC → local time. Null: the device's time zone.</param>
        public DailyService(GameState state, GameDatabase database, IClock clock, Func<DateTime, DateTime> toLocal = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.database = database ?? throw new ArgumentNullException(nameof(database));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.toLocal = toLocal ?? (utc => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local));
            if (state.daily == null) state.daily = new DailyData();
        }

        DailyData Data => state.daily;
        DailyRules Rules => database.Daily;

        /// <summary>Today's local date, "yyyy-MM-dd".</summary>
        public string Today => toLocal(clock.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Local time until the next day starts (for "new missions in 5 h").</summary>
        public TimeSpan UntilTomorrow
        {
            get
            {
                DateTime local = toLocal(clock.UtcNow);
                return local.Date.AddDays(1) - local;
            }
        }

        static bool IsLater(string day, string than) => string.CompareOrdinal(day ?? "", than ?? "") > 0;

        // ---------- Calendar ----------

        public int CalendarLength => Rules.calendar != null ? Rules.calendar.Count : 0;

        /// <summary>The day (1-based) of the next gift in the cycle.</summary>
        public int NextCalendarDay => CalendarLength > 0 ? Data.calendarDaysClaimed % CalendarLength + 1 : 0;

        /// <summary>Gifts already claimed in the current cycle (0 right after day 7).</summary>
        public int ClaimedInCycle => CalendarLength > 0 ? Data.calendarDaysClaimed % CalendarLength : 0;

        /// <summary>True once per local day: a missed day costs nothing, the next gift just waits.</summary>
        public bool CanClaimCalendar => CalendarLength > 0 && IsLater(Today, Data.lastCalendarDay);

        public IReadOnlyList<ResourceAmount> CalendarReward(int day)
        {
            if (day < 1 || day > CalendarLength) return new List<ResourceAmount>();
            return Rules.calendar[day - 1]?.reward ?? new List<ResourceAmount>();
        }

        /// <summary>Gives today's gift. Returns what was given (empty if it was already claimed today).</summary>
        public List<ResourceAmount> ClaimCalendar(Wallet wallet)
        {
            if (!CanClaimCalendar) return new List<ResourceAmount>();
            var reward = new List<ResourceAmount>(CalendarReward(NextCalendarDay));
            wallet.Add(reward);
            Data.calendarDaysClaimed++;
            Data.lastCalendarDay = Today;
            return reward;
        }

        // ---------- Missions ----------

        /// <summary>True when the missions are from an earlier day and <see cref="Refresh"/> would set up new ones.</summary>
        public bool NeedsRefresh => Rules.missionsPerDay > 0 && IsLater(Today, Data.missionsDay);

        /// <summary>
        /// On a new day: gives finished-but-unclaimed missions from before, then picks today's. Safe to call often.
        /// </summary>
        public DailyRefresh Refresh(Wallet wallet)
        {
            if (!NeedsRefresh) return DailyRefresh.None;

            var autoClaimed = new List<string>();
            var reward = new List<ResourceAmount>();
            foreach (MissionProgress m in Data.missions)
            {
                MissionDefinition d = Rules.FindMission(m.id);
                if (d == null || m.claimed || m.progress < d.target) continue;
                autoClaimed.Add(m.id);
                reward.AddRange(d.reward);
            }
            if (reward.Count > 0) wallet.Add(reward);

            Data.missionsDay = Today;
            Data.missions = Pick(Today);
            var ids = new List<string>();
            foreach (MissionProgress m in Data.missions) ids.Add(m.id);
            return new DailyRefresh(true, autoClaimed, reward, ids);
        }

        /// <summary>Today's missions, in order. Call <see cref="Refresh"/> first on a new day.</summary>
        public IReadOnlyList<MissionProgress> Missions => Data.missions;

        public MissionDefinition Definition(MissionProgress m) => m != null ? Rules.FindMission(m.id) : null;

        public bool IsComplete(MissionProgress m)
        {
            MissionDefinition d = Definition(m);
            return d != null && m.progress >= d.target;
        }

        /// <summary>Counts an action towards today's missions of that kind (call <see cref="Refresh"/> first).</summary>
        public void Record(MissionKind kind, int amount)
        {
            if (amount <= 0) return;
            foreach (MissionProgress m in Data.missions)
            {
                MissionDefinition d = Rules.FindMission(m.id);
                if (d == null || d.kind != kind || m.claimed) continue;
                m.progress = Math.Min(d.target, m.progress + amount);
            }
        }

        /// <summary>Gives a finished mission's reward. Returns it, or empty if it isn't finished or was claimed.</summary>
        public List<ResourceAmount> ClaimMission(string id, Wallet wallet)
        {
            foreach (MissionProgress m in Data.missions)
            {
                if (m.id != id) continue;
                if (m.claimed || !IsComplete(m)) return new List<ResourceAmount>();
                var reward = new List<ResourceAmount>(Rules.FindMission(id).reward);
                wallet.Add(reward);
                m.claimed = true;
                return reward;
            }
            return new List<ResourceAmount>();
        }

        /// <summary>A gift or a finished mission waiting to be claimed (for the tab's red dot).</summary>
        public bool AnythingToClaim
        {
            get
            {
                if (CanClaimCalendar) return true;
                foreach (MissionProgress m in Data.missions) if (!m.claimed && IsComplete(m)) return true;
                return false;
            }
        }

        /// <summary>Picks the day's missions: the same set for the same date, only ones the player can do.</summary>
        List<MissionProgress> Pick(string day)
        {
            bool anyCleared = state.expeditions != null && state.expeditions.cleared != null && state.expeditions.cleared.Count > 0;
            var pool = new List<MissionDefinition>();
            if (Rules.missions != null)
            {
                foreach (MissionDefinition d in Rules.missions)
                {
                    if (d == null || string.IsNullOrEmpty(d.id)) continue;
                    if (d.afterFirstClear && !anyCleared) continue;
                    pool.Add(d);
                }
            }

            var rng = new Random(StableHash(day));
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                MissionDefinition t = pool[i];
                pool[i] = pool[j];
                pool[j] = t;
            }

            var picked = new List<MissionProgress>();
            for (int i = 0; i < pool.Count && picked.Count < Rules.missionsPerDay; i++) picked.Add(new MissionProgress { id = pool[i].id });
            return picked;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s ?? "") h = h * 31 + c;
                return h;
            }
        }
    }
}
